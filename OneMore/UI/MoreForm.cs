//************************************************************************************************
// Copyright © 2016 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.UI
{
	using River.OneMoreAddIn.Settings;
	using System;
	using System.Collections.Generic;
	using System.ComponentModel;
	using System.Diagnostics;
	using System.Drawing;
	using System.Threading.Tasks;
	using System.Windows.Automation;
	using System.Windows.Forms;


	public interface IOneMoreWindow : IDisposable
	{
	}


	internal class MoreForm : Form, IOneMoreWindow
	{
		public event EventHandler ModelessClosed;

		protected readonly ThemeManager manager;
		protected readonly ILogger logger;

		private const int BoundsLookupTimeout = 2000;

		private ApplicationContext appContext;
		private bool modeless = false;
		private IntPtr oneNoteHandle = IntPtr.Zero;

		private bool elevatedWithOneNote;
		private int processId;
		private int trackedId;
		private Font ambientFont;
		private int currentDpi;

		// controls and tool strip items whose non-ambient fonts have been DPI scaled
		private readonly System.Collections.Generic.HashSet<object> scaledFonts = new();


		public MoreForm()
		{
			Properties.Resources.Culture = AddIn.Culture;
			manager = ThemeManager.Instance;
			logger = Logger.Current;

			// The designers were authored at 150% with Microsoft Sans Serif 8.25pt as the
			// ambient font (AutoScaleDimensions 9F,20F). Control.DefaultFont comes from the
			// system and is not rescaled per monitor, so pin the font to keep AutoScaleMode.Font
			// deterministic on 100%, high-DPI and RDP displays. Skip at design time or the
			// VS designer will serialize this font into every derived Designer.cs.
			//
			// The font size is also scaled by actual/system DPI so the layout follows the
			// monitor even when the process's system DPI is stale, see GetAmbientFontScale.
			if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
			{
				var (dpi, _) = Scaling.GetDpiValues();
				currentDpi = (int)dpi;
				ambientFont = CreateAmbientFont(currentDpi);
				Font = ambientFont;
			}
		}


		private static Font CreateAmbientFont(int dpi)
		{
			return new Font(
				"Microsoft Sans Serif", 8.25F * Scaling.GetAmbientFontScale(dpi));
		}


		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				ambientFont?.Dispose();
				ambientFont = null;
			}

			base.Dispose(disposing);
		}


		/// <summary>
		/// Gets or sets the control that should be focused by default when the form is loaded.
		/// </summary>
		protected Control DefaultControl { get; set; }


		/// <summary>
		/// Gets or sets whether this form tracks the elevation of any ONENOTE window and,
		/// based on user preference, will elevate this form as well.
		/// </summary>
		public bool ElevatedWithOneNote
		{
			get => elevatedWithOneNote;

			set
			{
				elevatedWithOneNote = value;
				processId = Process.GetCurrentProcess().Id;
				trackedId = processId;
			}
		}


		/// <summary>
		/// Gets or sets whether the location has been set by the caller and should NOT be
		/// overriden by the OnLoad method below...
		/// </summary>
		public bool ManualLocation { get; set; } = false;


		/// <summary>
		/// Opt-in: when true, this form's Size is saved when it closes and restored
		/// when it next loads, keyed by the derived class's type name. Only meant for
		/// forms with a sizable FormBorderStyle (Sizable / SizableToolWindow).
		/// </summary>
		protected bool RememberSize { get; set; } = false;


		/// <summary>
		/// Lets inheritors opt out of the user's dialog opacity preference, e.g. forms
		/// that manage their own opacity such as MoreBubbleWindow
		/// </summary>
		protected bool ApplyDialogOpacity { get; set; } = true;


		/// <summary>
		/// Lets inheritors disable theming for specialized cases like TimerWindow
		/// </summary>
		protected bool ThemeEnabled { get; set; } = true;


		/// <summary>
		/// Sets the absolute vertical offset in pixels from "centered" that you want to
		/// position this window upon load. This can be either a positive or negative value.
		/// </summary>
		public int VerticalOffset { private get; set; }


		/// <summary>
		/// The smallest dialog opacity percentage the user can choose.
		/// </summary>
		public const int MinOpacityPercent = 70;


		/// <summary>
		/// Gets the user's preferred dialog opacity percentage, 70 to 100 inclusive, as
		/// saved by the General settings sheet; 100 if not set or invalid.
		/// </summary>
		public static int GetDialogOpacityPercent()
		{
			var percent = new SettingsProvider()
				.GetCollection(nameof(GeneralSheet))
				.Get("dialogOpacity", 100);

			if (percent <= 0 || percent > 100)
			{
				return 100;
			}

			return Math.Max(percent, MinOpacityPercent);
		}


		private static double GetDialogOpacity()
		{
			return GetDialogOpacityPercent() / 100.0;
		}


		// - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

		/// <summary>
		/// Determines if the main OneNote thread culture differs from our default design-time
		/// language, English. If true, then the Localize method should be called.
		/// </summary>
		/// <returns></returns>
		protected static bool NeedsLocalizing()
		{
			return Translator.NeedsLocalizing();
		}


		/// <summary>
		/// Traslate the text of specified controls on this form
		/// </summary>
		/// <param name="keys">
		/// A list of control identifiers as described by TranslationHelper
		/// </param>
		/// <seealso cref="River.OneMoreAddIn.UI.Translator"/>
		protected void Localize(string[] keys)
		{
			Translator.Localize(this, keys);
		}


		/// <summary>
		/// In order for a dialog to interact with OneNote, it must run modeless so it doesn't
		/// block the OneNote main UI thread. This method runs the current form as a modeless
		/// window and invokes the specified callbacks upon OK and Cancel.
		/// </summary>
		/// <param name="closedAction">
		/// An event handler to run when the modeless dialog is closed
		/// </param>
		/// <param name="topDelta">
		/// Optionally percentage of the dialog height to subtract from the top coordinate, 0-100
		/// </param>
		public void RunModeless(EventHandler closedAction = null, int topDelta = 0)
		{
			StartPosition = FormStartPosition.Manual;
			modeless = true;

			// must happen before centering below, which reads Width/Height, and before
			// OnLoad's own RestoreSize call, which runs too late here because OnLoad
			// skips re-centering entirely for modeless forms (see OnLoad)
			if (RememberSize)
			{
				RestoreSize();
			}

			var rect = new Native.Rectangle();
			using (var one = new OneNote())
			{
				Native.GetWindowRect(one.WindowHandle, ref rect);
				oneNoteHandle = one.WindowHandle;
			}

			var yoffset = (int)(Height * topDelta / 100.0);

			Location = new Point(
				(rect.Left + ((rect.Right - rect.Left) / 2)) - (Width / 2),
				(rect.Top + ((rect.Bottom - rect.Top) / 2)) - (Height / 2) - yoffset
				);

			RunModelessCore(closedAction);
		}


		/// <summary>
		/// Runs the current form as a modeless window positioned at an explicit screen
		/// location rather than centered over the OneNote window, e.g. for a popup that
		/// must be anchored near a specific point on the page.
		/// </summary>
		/// <param name="location">The explicit screen location for the form</param>
		/// <param name="closedAction">
		/// An event handler to run when the modeless dialog is closed
		/// </param>
		public void RunModeless(Point location, EventHandler closedAction = null)
		{
			StartPosition = FormStartPosition.Manual;
			modeless = true;
			ManualLocation = true;
			Location = location;

			using (var one = new OneNote())
			{
				oneNoteHandle = one.WindowHandle;
			}

			RunModelessCore(closedAction);
		}


		private void RunModelessCore(EventHandler closedAction)
		{
			if (closedAction != null)
			{
				ModelessClosed += (sender, e) => { closedAction(sender, e); };
			}

			if (Application.MessageLoop)
			{
				// starting a second message loop on a single thread is not a valid operation
				// so just display the form if we already have a message loop
				Show();
				return;
			}

			appContext = new ApplicationContext(this);
			Application.Run(appContext);
		}


		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			if (RememberSize && WindowState == FormWindowState.Normal)
			{
				SaveSize();
			}

			base.OnFormClosed(e);
			appContext?.Dispose();

			if (oneNoteHandle != IntPtr.Zero)
			{
				// OneMore runs in dllhost.exe (COM surrogate), not ONENOTE.EXE, so closing
				// this dialog does not automatically hand foreground focus back to
				// ONENOTE.EXE's window - it can be left on this (now-closing) dllhost window
				// or nowhere in particular. Until the user manually reactivates OneNote (a
				// click, or typing into it), HotkeyManager's WndProc gate - which only
				// dispatches WM_HOTKEY when GetForegroundWindow() belongs to oneNotePID -
				// silently swallows every hotkey press. This call is allowed to succeed
				// without the AttachThreadInput dance that Elevate() needs, because this
				// window is itself still the foreground window and just received the input
				// (e.g. OK/Cancel/Escape) that's closing it - one of the documented
				// exceptions to the SetForegroundWindow restriction. This applies equally
				// to modal ShowDialog(owner) dialogs (oneNoteHandle captured in OnShown from
				// the native owner) and modeless RunModeless dialogs (captured up front) -
				// without it, a modal OK handler that goes on to make a blocking COM call
				// back into OneNote can lose the foreground race to some other app before
				// Windows' default owned-window reactivation gets around to it.
				Native.SetForegroundWindow(oneNoteHandle);
			}

			if (ElevatedWithOneNote)
			{
				// undo the AddAutomationFocusChangedEventHandler from OnShown; otherwise this
				// (now disposed) form keeps receiving process-wide focus-change callbacks and
				// Elevate() throws ObjectDisposedException on every one of them, silently, for
				// as long as the process lives - this compounds quickly for dialogs that are
				// shown and closed repeatedly, like CompleteHashtagDialog.
				//
				// This must NOT run inline here: Automation.RemoveAutomationFocusChangedEventHandler
				// synchronizes with the UI Automation provider infrastructure and can block for
				// several seconds. Since ModelessClosed (below) is what releases the owning
				// command's re-entry guard and clears its static dialog reference, blocking here
				// blocks that cleanup too - every hotkey/ribbon invocation in the meantime sees
				// a stale, already-disposed dialog and silently no-ops via Elevate()'s IsDisposed
				// check, making the dialog appear unable to reopen for however long this call
				// happens to take. Run it fire-and-forget instead; OnFocusChanged's own IsDisposed
				// guard already makes any straggling callback in the meantime harmless.
				Task.Run(() =>
				{
					try
					{
						Automation.RemoveAutomationFocusChangedEventHandler(OnFocusChanged);
					}
					catch
					{
						// best-effort cleanup; a failure here just leaves a harmless
						// (IsDisposed-guarded) stale handler registered
					}
				});
			}

			ModelessClosed?.Invoke(this, e);
		}


		/*========================================================================================
		//

		Event Handlers run in this sequence: OnActivated... OnLoad... OnShown

		Through a bit of voodoo and dark incantations, we attempt to handle all cases that
		need to elevate or surface new or existing dialogs. Dialogs are invoked from and through
		the OneNote Interop COM API, making ownership and parent/child relationships muddy.

		There are two distinct invocation scenarios:

			- Invoking a command from the OneNote ribbon UI and the OneMore menus. In this case,
			  there is a disconnect between the OneNote native thread and the OneMore dllhost
			  managed thread, making it impossible to Activate the dialog and capture input

			- Invoking a command as a hotkey. In this case, OneNote somehow hands input capture
			  over to the dialog. (Is there a property somewhere that indicates a difference?)
		
		Here are a couple of examples:

			- The palette uses System.Window.Forms.Form.ShowDialog() to create a modal dialog
			- Mardown preview is a wrapper of WebViewDialog which needs an STA context
			- Hashtag uses MoreForm.RunModeless() to create a modeless dialog

		ShowDialog pretty much takes care of itself.
		RunModeless is isolated into its own ApplicationContext.

		Microsoft actively does whatever it can to prevent an app from selecting a random window
		to SetActive or capture keyboard input. Security experts tend to think this is a threat.

		- - - - > >

		So the conclusion is that the code below is a careful balance that eliminates the
		OneNote window from flickering when CommandPalette is opened, but also allows proper
		elevation for all other windows, with the concession that we don't really allow
		persistent TopMost for any OneMore dialog.

		//
		//======================================================================================*/

		/// <summary>
		/// Gets whether a modeless form calls Elevate(false) every time it is activated.
		/// Forms that must never fight for foreground (e.g. Navigator) override this.
		/// </summary>
		protected virtual bool ElevateOnActivate => true;


		protected override void OnActivated(EventArgs e)
		{
			//logger.WriteLine($"MoreForm.OnActivated [{Text}]");

			base.OnActivated(e);

			if (modeless && ElevateOnActivate)
			{
				// will get called twice, but it's needed to ensure RunModeless dialogs like
				// FindHashtagDialog is elevated properly
				Elevate(false);
			}
		}


		protected override void OnLoad(EventArgs e)
		{
			#region LoadControls() for themes
			static void LoadControls(Control.ControlCollection controls)
			{
				foreach (Control child in controls)
				{
					if (child is ILoadControl loader)
					{
						loader.OnLoad();
					}

					if (child.Controls.Count > 0)
					{
						LoadControls(child.Controls);
					}
				}
			}
			#endregion

			if (!DesignMode)
			{
				// fonts that don't inherit the ambient font, e.g. ToolStrip or designer-assigned
				Scaling.ScaleExplicitFonts(
					this, Scaling.GetAmbientFontScale(Scaling.GetDpi(this)), scaledFonts, false);
			}

			if (ThemeEnabled)
			{
				manager.InitializeTheme(this);
			}

			// only override the default; forms that set their own opacity, e.g. hidden worker
			// dialogs, are left alone
			if (!DesignMode && ApplyDialogOpacity && Opacity == 1.0)
			{
				Opacity = GetDialogOpacity();
			}

			LoadControls(Controls);

			LogDpi("OnLoad");

			//logger.WriteLine($"MoreForm.OnLoad try focus");
			TryFocus();

			if (RememberSize && !DesignMode)
			{
				RestoreSize();
			}

			// RunModeless has already set location so don't repeat that here and only set
			// location if inheritor hasn't declined by setting it to zero. Also, we're doing
			// this in OnLoad so it doesn't visually "jump" as it would if done in OnShown
			if (DesignMode || modeless)
			{
				//logger.WriteLine($"MoreForm.OnLoad calling base due to modeless...");
				base.OnLoad(e);
				//logger.WriteLine($"MoreForm.OnLoad returning due to modeless");
				return;
			}

			if (!ManualLocation && StartPosition == FormStartPosition.Manual)
			{
				CenterOnOneNote();
			}

			if (VerticalOffset != 0)
			{
				StartPosition = FormStartPosition.Manual;
				var x = Location.X < 0 ? 0 : Location.X;
				var y = Location.Y + VerticalOffset;

				Location = new Point(x, y < 0 ? 0 : y);

				//logger.WriteLine($"MoreForm.OnLoad vertical offset {Location.X}x{Location.Y}");
			}

			//logger.WriteLine($"MoreForm.OnLoad calling base...");
			base.OnLoad(e);
			//logger.WriteLine($"MoreForm.OnLoad after base");
		}


		// Centers this form over the OneNote window that owns it. OneNote may be hung, or may
		// itself be waiting on this thread, so this must never make an unbounded call into it
		private void CenterOnOneNote()
		{
			var bounds = Rectangle.Empty;

			var owner = FindForeignOwner();
			if (owner != IntPtr.Zero)
			{
				// plain Win32 reads; unlike a COM call, these cannot block on a hung OneNote
				var rect = new Native.Rectangle();
				if (Native.GetWindowRect(owner, ref rect))
				{
					bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
				}
			}

			if (bounds.IsEmpty)
			{
				/***** ********************************************************** *****/
				/*****                                                            *****/
				/*****  DO NOT SET A BREAKPOINT PRIOR TO THIS POINT IN THE CODE   *****/
				/*****  otherwise the call to new OneNote() will hang!            *****/
				/*****                                                            *****/
				/*****  If a breakpoint IS set prior to this, you MUST attach     *****/
				/*****  the debugger or Debugger.IsAttached will be false and     *****/
				/*****  the call to new OneNote() will hang!                      *****/
				/*****                                                            *****/
				/***** ********************************************************** *****/

				if (Debugger.IsAttached)
				{
					return;
				}

				bounds = ReadOneNoteBounds();
			}

			if (bounds.IsEmpty)
			{
				bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
			}

			Location = new Point(
				bounds.Left + (bounds.Width - Width) / 2,
				bounds.Top + (bounds.Height - Height) / 2);
		}


		// Walks up the chain of owners to the first window that belongs to another process,
		// which is the OneNote window given to ShowDialog; IntPtr.Zero if there is none
		private IntPtr FindForeignOwner()
		{
			Native.GetWindowThreadProcessId(Handle, out var ownProcessId);

			var handle = Native.GetWindow(Handle, Native.GW_OWNER);
			while (handle != IntPtr.Zero)
			{
				Native.GetWindowThreadProcessId(handle, out var ownerProcessId);
				if (ownerProcessId != ownProcessId)
				{
					return Native.GetAncestor(handle, Native.GA_ROOT);
				}

				handle = Native.GetWindow(handle, Native.GW_OWNER);
			}

			return IntPtr.Zero;
		}


		// Asks OneNote where its current window is, giving up if it does not answer in time
		private Rectangle ReadOneNoteBounds()
		{
			try
			{
				var lookup = Task.Run(async () =>
				{
					await using var one = new OneNote();
					return one.GetCurrentMainWindowBounds();
				});

				if (lookup.Wait(BoundsLookupTimeout))
				{
					return lookup.Result;
				}

				logger.WriteLine(
					$"OneNote did not report its window within {BoundsLookupTimeout}ms");
			}
			catch (AggregateException exc)
			{
				logger.WriteLine("could not find the OneNote window", exc);
			}

			return Rectangle.Empty;
		}


		/// <summary>
		/// Handles WM_DPICHANGED, sent when the DPI of the monitor hosting this form changes,
		/// which includes moving the form to another monitor, changing the display scale or
		/// attaching/detaching a remote session.
		/// </summary>
		/// <remarks>
		/// WinForms is unreliable here: inside this host its DeviceDpi stays at the value it
		/// had at startup and it does not rescale the form, so it is not asked to. The message
		/// is handled completely here instead by resizing the pinned ambient font, which
		/// AutoScaleMode.Font turns into a proportional rescale of the whole layout.
		/// </remarks>
		protected override void WndProc(ref Message m)
		{
			if (m.Msg == Native.WM_DPICHANGED && !DesignMode)
			{
				HandleDpiChanged(m);
				m.Result = IntPtr.Zero;
				return;
			}

			base.WndProc(ref m);
		}


		private void HandleDpiChanged(Message m)
		{
			var newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
			var oldDpi = currentDpi;
			if (newDpi <= 0 || newDpi == oldDpi)
			{
				return;
			}

			currentDpi = newDpi;
			LogDpi($"WM_DPICHANGED {oldDpi}->{newDpi} before");

			var factor = oldDpi > 0 ? newDpi / (float)oldDpi : 1f;
			var suggested = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.RECT>(
				m.LParam);

			SuspendLayout();
			try
			{
				if (AutoScaleMode != AutoScaleMode.Font)
				{
					// no font-driven autoscale, so scale bounds explicitly
					Scale(new SizeF(factor, factor));
				}

				// with AutoScaleMode.Font this changes the layout proportionally
				var previous = ambientFont;
				ambientFont = CreateAmbientFont(newDpi);
				Font = ambientFont;
				previous?.Dispose();

				if (oldDpi > 0)
				{
					Scaling.ScaleExplicitFonts(this, factor, scaledFonts, true);
				}

				BroadcastDpiChange(Controls, oldDpi, newDpi);
				OnDpiScaleChanged(oldDpi, newDpi);
			}
			finally
			{
				ResumeLayout(true);
			}

			// keep the window where Windows suggested after the move
			SetBounds(suggested.Left, suggested.Top, Width, Height);

			LogDpi($"WM_DPICHANGED {oldDpi}->{newDpi} after");
		}

		/// <summary>
		/// Notifies the given control and its descendants of a DPI change. Use this for
		/// controls the form holds but that are not currently in its control tree, such as
		/// hidden sheets, and so were not reached by the form's own notification.
		/// </summary>
		protected static void NotifyDpiChanged(Control root, int oldDpi, int newDpi)
		{
			if (root is IDpiAware aware)
			{
				aware.OnDpiChanged(oldDpi, newDpi);
			}

			BroadcastDpiChange(root.Controls, oldDpi, newDpi);
		}


		private static void BroadcastDpiChange(Control.ControlCollection controls, int oldDpi, int newDpi)
		{
			foreach (Control child in controls)
			{
				if (child is IDpiAware aware)
				{
					aware.OnDpiChanged(oldDpi, newDpi);
				}

				if (child.Controls.Count > 0)
				{
					BroadcastDpiChange(child.Controls, oldDpi, newDpi);
				}
			}
		}


		/// <summary>
		/// Allows an inheritor to recalculate DPI-dependent values cached by the form itself,
		/// called after all IDpiAware descendants have been notified. DeviceDpi already
		/// reflects the new DPI.
		/// </summary>
		protected virtual void OnDpiScaleChanged(int oldDpi, int newDpi)
		{
		}


		private static uint GetSystemDpi()
		{
			try
			{
				return Native.GetDpiForSystem();
			}
			catch (EntryPointNotFoundException)
			{
				return 0;
			}
		}


		private void LogDpi(string where)
		{
			//var (dpiX, _) = Scaling.GetDpiValues();
			//var (fx, _) = Scaling.GetScalingFactors();
			//var windowDpi = Scaling.GetDpi(this);
			//if (currentDpi == 0)
			//{
			//	currentDpi = windowDpi;
			//}

			//logger.Verbose(
			//	$"{GetType().Name}.{where} DeviceDpi={DeviceDpi} windowDpi={windowDpi} " +
			//	$"systemDpi={GetSystemDpi()} primaryDpi={dpiX} size={Width}x{Height} " +
			//	$"client={ClientSize.Width}x{ClientSize.Height} " +
			//	$"factor={fx:0.##} autoScale={AutoScaleFactor.Width:0.##}x{AutoScaleFactor.Height:0.##} " +
			//	$"font={Font.SizeInPoints}pt");
		}


		/// <summary>
		/// Masks the form with rounded corners sized to its current dimensions. Call this from
		/// OnLoad and OnSizeChanged rather than the constructor, so the mask matches the size
		/// and DPI the form actually has after autoscaling.
		/// </summary>
		/// <param name="designRadius">
		/// The corner ellipse diameter as authored at 150% (144 DPI), like the Designer layouts
		/// </param>
		protected void ApplyRoundedRegion(int designRadius)
		{
			var radius = (int)Math.Round(designRadius * Scaling.GetDpi(this) / 144f);

			var handle = Native.CreateRoundRectRgn(0, 0, Width, Height, radius, radius);
			var previous = Region;
			Region = Region.FromHrgn(handle);
			previous?.Dispose();

			// Region.FromHrgn copies the GDI region so the original handle can be released
			Native.DeleteObject(handle);
		}


		protected override void OnShown(EventArgs e)
		{
			//logger.WriteLine($"showing [{Text}]");
			base.OnShown(e);
			TryFocus();

			if (oneNoteHandle == IntPtr.Zero)
			{
				// RunModeless already captured this above; for a modal ShowDialog(owner)
				// dialog, WinForms sets the native GWL_HWNDPARENT owner (from the IWin32Window
				// passed to ShowDialog) when the handle is created, well before OnShown fires,
				// so pick it up here to feed the same OnFormClosed restoration below.
				var candidate = Native.GetWindow(Handle, Native.GW_OWNER);
				if (candidate != IntPtr.Zero)
				{
					oneNoteHandle = candidate;
				}
			}

			if (ElevatedWithOneNote)
			{
				// Must not run inline here: Automation.AddAutomationFocusChangedEventHandler
				// synchronizes with the UI Automation provider infrastructure and can block for
				// several seconds - the same cost proven out on the RemoveAutomationFocus-
				// ChangedEventHandler side in OnFormClosed below. Since OnShown runs before the
				// message loop gets back around to painting this form's child controls, blocking
				// here shows up as a multi-second delay between the window appearing and its
				// controls actually painting. This is especially likely to contend with a
				// still-in-flight background Remove from a just-closed dialog of the same kind
				// (e.g. reopening this dialog in quick succession), since both sides now run
				// off-thread instead of being serialized by one blocking the other.
				Task.Run(() =>
				{
					try
					{
						Automation.AddAutomationFocusChangedEventHandler(OnFocusChanged);
					}
					catch
					{
						// best-effort; a failure here just means this form won't elevate
						// automatically when ONENOTE regains focus
					}
				});
			}
		}


		private void TryFocus()
		{
			if (DesignMode)
			{
				return;
			}

			if (DefaultControl is not null)
			{
				//logger.WriteLine("focusing on default control");
				DefaultControl.FindForm()?.Activate();
				DefaultControl.Select();
				DefaultControl.Focus();
			}
		}


		/// <summary>
		/// Uses Windows Automation to track when a main ONENOTE window is focused or elevated
		/// on top of other windows, and elevates this form. Typically used for NavigatorWindow.
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="e"></param>
		private void OnFocusChanged(object sender, AutomationFocusChangedEventArgs e)
		{
			// defensive guard against any stale handler still registered on a disposed form,
			// e.g. from a session predating the OnFormClosed cleanup added alongside this
			if (IsDisposed)
			{
				return;
			}

			if (sender is AutomationElement element)
			{
				try
				{
					// this fires for every focus change on the desktop, so bail out cheaply
					// when focus moved within the process already being tracked
					var pid = element.Current.ProcessId;
					if (pid == trackedId && !TopMost)
					{
						return;
					}

					string name;
					using (var process = Process.GetProcessById(pid))
					{
						name = process.ProcessName;
					}

					// transient system UI such as the Win+. emoji panel; ignore it entirely so
					// we neither submerge nor treat the return to ONENOTE as a new activation,
					// and never disturb the foreground window the panel will insert into
					if (TransientHosts.Contains(name))
					{
						return;
					}

					// elevates this form notop of ONENOTE when ONENOTE is elevated, but also allows
					// ONENOTE to be on top of this window when switching immediately from this
					// window to ONENOTE

					if (name == "ONENOTE" && trackedId != pid && trackedId != processId)
					{
						//logger.WriteLine($"focused tracking elevating");
						// z-order only; must not take foreground from ONENOTE
						RunOnUIThread(() => SetZOrderWithoutActivating(true));
					}
					else if (name != "ONENOTE" && pid != processId && TopMost)
					{
						// some other application took focus away from ONENOTE; let this
						// window submerge along with ONENOTE instead of staying stuck on top.
						// The TopMost setter would activate this window, stealing foreground.
						RunOnUIThread(() => SetZOrderWithoutActivating(false));
					}

					trackedId = pid;
				}
				catch (Exception)
				{
					// the element or its process went away between the event and the lookup;
					// an exception escaping this UIA callback must not reach the thread pool
				}
			}
		}


		private static readonly HashSet<string> TransientHosts = new(StringComparer.OrdinalIgnoreCase)
		{
			"TextInputHost", "ApplicationFrameHost", "ShellExperienceHost"
		};


		/// <summary>
		/// Changes topmost state via SetWindowPos with SWP_NOACTIVATE. Unlike the TopMost
		/// property setter, this never activates the window or changes the foreground window.
		/// </summary>
		private void SetZOrderWithoutActivating(bool topmost)
		{
			if (IsDisposed || !IsHandleCreated)
			{
				return;
			}

			Native.SetWindowPos(Handle,
				topmost ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST,
				0, 0, 0, 0,
				Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
		}


		// window changes must happen on the form's own thread, not the UIA callback thread
		private void RunOnUIThread(Action action)
		{
			if (IsDisposed || !IsHandleCreated)
			{
				return;
			}

			try
			{
				if (InvokeRequired)
				{
					BeginInvoke(action);
				}
				else
				{
					action();
				}
			}
			catch (Exception exc) when (exc is ObjectDisposedException or InvalidOperationException)
			{
				// closed while marshalling
			}
		}


		/// <summary>
		/// Modeless dialogs would appear behind the OneNote window by default
		/// so this forces the dialog to the foreground
		/// </summary>
		/// <param name="keepTop">True to maintain this form as a TopMost form</param>
		public void Elevate(bool keepTop = true)
		{
			if (DesignMode || IsDisposed)
			{
				return;
			}

			//logger.WriteLine($"elevating [{Text}]");

			if (modeless)
			{
				BringToFront();
			}

			// Temporarily share the input queue with the foreground thread so that
			// SetForegroundWindow succeeds regardless of which process has foreground rights.
			// This is needed because OneMore runs in dllhost.exe (COM surrogate), not ONENOTE.EXE,
			// and by the time dialogs are shown the original COM call / WM_HOTKEY rights are gone.
			try
			{
				var foreground = Native.GetForegroundWindow();
				if (!IsDisposed && IsHandleCreated && foreground != IntPtr.Zero && foreground != Handle)
				{
					uint foregroundThread = Native.GetWindowThreadProcessId(foreground, out _);
					uint currentThread = Native.GetCurrentThreadId();

					bool attached = foregroundThread != currentThread &&
						Native.AttachThreadInput(foregroundThread, currentThread, true);

					Native.SetForegroundWindow(Handle);
					Native.BringWindowToTop(Handle);

					if (attached)
					{
						Native.AttachThreadInput(foregroundThread, currentThread, false);
					}
				}
			}
			catch (ObjectDisposedException)
			{
				// the dialog can close and dispose itself between the IsDisposed/IsHandleCreated
				// checks above and the Handle access, racing with this call on another thread
				return;
			}

			// TopMost toggle ensures the window appears above OneNote in z-order
			TopMost = false;
			TopMost = true;
			TopMost = keepTop;

			if (!IsDisposed)
			{
				try
				{
					Select();
					Focus();
				}
				catch
				{
					// swallow disposed exception
				}
			}
		}


		public virtual void OnThemeChange()
		{
		}


		private void RestoreSize()
		{
			var settings = new SettingsProvider().GetCollection(GetType().Name);
			if (!settings.Contains("width") || !settings.Contains("height"))
			{
				return;
			}

			// the size was saved in pixels at the DPI recorded with it; convert to the DPI
			// this form is at now. Sizes saved before the DPI was recorded are used as is.
			var savedDpi = settings.Get("dpi", 0);
			var factor = savedDpi > 0 && currentDpi > 0 ? currentDpi / (float)savedDpi : 1f;

			var screen = Screen.FromControl(this);
			var width = Math.Min(
				(int)Math.Round(settings.Get("width", Width) * factor), screen.WorkingArea.Width);
			var height = Math.Min(
				(int)Math.Round(settings.Get("height", Height) * factor), screen.WorkingArea.Height);

			if (MinimumSize.Width > 0)
			{
				width = Math.Max(width, MinimumSize.Width);
			}

			if (MinimumSize.Height > 0)
			{
				height = Math.Max(height, MinimumSize.Height);
			}

			Size = new Size(width, height);
		}


		private void SaveSize()
		{
			var provider = new SettingsProvider();
			var settings = provider.GetCollection(GetType().Name);
			settings.Add("width", Width);
			settings.Add("height", Height);
			settings.Add("dpi", currentDpi);
			provider.SetCollection(settings);
			provider.Save();
		}
	}
}
