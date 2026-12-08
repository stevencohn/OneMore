//************************************************************************************************
// Copyright © 2020 Steven M Cohn. All rights reserved.
//************************************************************************************************

#pragma warning disable IDE1006 // Naming Styles

namespace River.OneMoreAddIn.UI
{
	using System;
	using System.Threading;
	using System.Threading.Tasks;
	using System.Windows.Forms;
	using Resx = Properties.Resources;


	/// <summary>
	/// Displays a dialog with a progress bar and, optionally, a cancel button.
	/// </summary>
	/// <remarks>
	/// Can run in one of three modes. For simple cases, call the default constructor and the
	/// progress bar is shown with a message area; the consumer is responsible for setting the
	/// maximum increment value, incrementing it during its own processing, and then closing the
	/// dialog when it's work is complete.
	/// 
	/// It can also run with a timer; call the constructor with a max seconds timeout value, set
	/// the initial message, and call ShowTimedDialog along with a callback. A cancel button is
	/// displayed. The dialog closes when the callback completes and returns DialogResult.Cancel.
	/// It also closes when the cancel button is pressed and returns DialogResult.Cancel. If the
	/// timer reaches Maximum seconds then the dialog is closed and returns DialogResult.Abort.
	/// 
	/// The third mode accepts an execution action that is run in the background by the dialog.
	/// The consumer is responsible for increment the progress and updating the status message.
	/// A cancel button is displayed that, when pressed, sets the cancelltion token and returns
	/// DialogResult.Cancel. If the execute action completes without cancellation OK is returned.
	/// </remarks>
	internal partial class ProgressDialog : MoreForm
	{
		private const int SimpleHeight = 112;
		private const int CancelHeight = 144;

		private CancellationTokenSource source;
		private bool positioned;
		private Thread pendingThread;

		// Func<p1, p2, Task> is the async equivalent of Action<p1, p2>
		private readonly Func<ProgressDialog, CancellationToken, Task> execute;


		/// <summary>
		/// Initializes a new dialog with message area and a progress bar; no cancellation is
		/// allowed. The consumer is responsible for setting the maximum, incrementing, and
		/// setting messages as events occur.
		/// </summary>
		public ProgressDialog()
		{
			Initialize(SimpleHeight);

			cancelButton.Visible = false;
		}


		/// <summary>
		/// Initializes a new dialog with message area, progress bar, and cancel button
		/// that is used as a time-boxed controller and intended to be combined with the
		/// ShowTimedDialog method. The given action is responsible for changing the message.
		/// No need to invoke SetMaximum as this will be done by ShowTimedDialog.
		/// </summary>
		/// <param name="maxSeconds">
		/// The maximum allotted seconds before the dialog times out and DialogResult.Cancel
		/// is returned
		/// </param>
		public ProgressDialog(int maxSeconds)
		{
			Initialize(CancelHeight);
			source = new CancellationTokenSource();
			SetMaximum(maxSeconds);
		}


		/// <summary>
		/// Initializes a new dialog with message area, progress bar, and a cancel button.
		/// Dialog should be started using RunModeless
		/// </summary>
		/// <param name="action">
		/// A callback invoked by the dialog and that contains the logic to execute. This action
		/// is passed a reference to the dialog so it can update its message and increment. The
		/// action should also periodically check the cancellation token and abort when true.
		/// </param>
		public ProgressDialog(Func<ProgressDialog, CancellationToken, Task> action)
		{
			Initialize(CancelHeight);

			source = new CancellationTokenSource();
			execute = action;
		}


		private void Initialize(int height)
		{
			InitializeComponent();

			(_, float factorY) = UI.Scaling.GetScalingFactors();
			Height = (int)Math.Round(height * factorY);

			if (NeedsLocalizing())
			{
				Text = Resx.ProgramName;

				Localize(new string[]
				{
					"cancelButton=word_Cancel"
				});
			}
		}


		/// <summary>
		/// 
		/// </summary>
		/// <param name="action"></param>
		/// <returns></returns>
		public DialogResult ShowDialogWithCancel(
			Func<ProgressDialog, CancellationToken, Task<bool>> action, bool cancelable = true)
		{
			cancelButton.Visible = cancelable;
			(_, float factorY) = UI.Scaling.GetScalingFactors();
			Height = (int)Math.Round(CancelHeight * factorY);

			source ??= new CancellationTokenSource();

			// position over OneNote *before* starting the background action below; that
			// action typically makes its own, possibly long-running, COM call into
			// OneNote (e.g. UpdateHierarchy), and OneNote's COM server is a single
			// threaded apartment that can only service one call at a time regardless of
			// which thread/proxy issues it. Positioning first, while OneNote is still
			// idle, avoids racing that call for OneNote's apartment - a race that, for a
			// slow action, this positioning call would otherwise lose, blocking OnLoad
			// and leaving the dialog unpainted until the action is essentially done
			PositionOverOneNote();

			try
			{
				// process should run in an STA thread otherwise it will conflict with
				// the OneNote MTA thread environment
				var thread = new Thread(async () =>
				{
					logger.WriteLine("starting action...");
					logger.StartClock();

					var ok = await action(this, source.Token);

					logger.WriteTime($"completed action ({(ok ? "OK" : "NOK")})");

					DialogResult = source.IsCancellationRequested
						? DialogResult.Abort
						: ok ? DialogResult.OK : DialogResult.Cancel;

					if (timer.Enabled)
					{
						timer.Stop();
					}

					Close();
				})
				{
					Name = $"{nameof(ProgressDialog)}Thread"
				};

				thread.SetApartmentState(ApartmentState.STA);
				thread.IsBackground = true;

				// don't start the thread until OnShown; the action calls SetMessage and
				// Close which must not touch the form before its handle is created on
				// this UI thread, otherwise handle creation races and Dispose can throw
				// "Dispose() cannot be called while doing CreateHandle()"
				pendingThread = thread;

				var result = ShowDialog();

				if (result == DialogResult.Cancel)
				{
					logger.WriteLine("clicked cancel");
					source.Cancel();

					if (thread.IsAlive)
					{
						thread.Abort();
					}
				}

				pendingThread = null;

				return result;
			}
			catch (Exception exc)
			{
				logger.WriteLine("error importing", exc);
			}

			return DialogResult.Cancel;
		}


		/// <summary>
		/// Shows the progress dialog with a timed progression and a callback action to
		/// invoke on a secondary thread.
		/// </summary>
		/// <param name="action">The callback method to invoke</param>
		/// <returns></returns>
		public DialogResult ShowTimedDialog(
			Func<ProgressDialog, CancellationToken, Task<bool>> action, bool cancelable = true)
		{
			timer.Tick += Tick;
			StartTimer();

			return ShowDialogWithCancel(action, cancelable);
		}


		// - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

		/// <summary>
		/// Called after Show()
		/// </summary>
		/// <param name="e"></param>
		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);

			if (execute == null && !positioned)
			{
				PositionOverOneNote();
			}
		}


		/// <summary>
		/// Positions this dialog centered over the current OneNote window. Makes a live
		/// COM call into OneNote, so should be called while OneNote's COM apartment is
		/// known to be idle - see the comment in ShowDialogWithCancel.
		/// </summary>
		private void PositionOverOneNote()
		{
			positioned = true;

			StartPosition = FormStartPosition.Manual;
			TopMost = true;

			// shown over another app's window, e.g. OneMoreCalendar, rather than over OneNote
			if (Owner is not null)
			{
				CenterToParent();
				return;
			}

			var rect = new Native.Rectangle();

			try
			{
				using var one = new OneNote();
				Native.GetWindowRect(one.WindowHandle, ref rect);
			}
			catch (Exception exc)
			{
				logger.WriteLine("error positioning progress dialog", exc);
			}

			if (rect.Right - rect.Left <= 0)
			{
				// no OneNote window; without this the dialog would land at the top-left
				// corner of the screen, partly off-screen
				CenterToScreen();
				return;
			}

			var yoffset = (int)(Height * 20 / 100.0);

			Location = new System.Drawing.Point(
				(rect.Left + ((rect.Right - rect.Left) / 2)) - (Width / 2),
				(rect.Top + ((rect.Bottom - rect.Top) / 2)) - (Height / 2) - yoffset
				);
		}


		/// <summary>
		/// Called after RunModeless()
		/// </summary>
		/// <param name="e"></param>
		protected override async void OnShown(EventArgs e)
		{
			base.OnShown(e);

			// the handle now exists on this thread so it is safe to start the timed action
			var thread = pendingThread;
			if (thread is not null)
			{
				pendingThread = null;
				thread.Start();
			}

			if (execute != null)
			{
				await Task.Factory.StartNew(async () =>
				{
					try
					{
						await execute(this, source.Token);
						DialogResult = DialogResult.OK;
						logger.WriteLine("progress dialog completed");
					}
					catch (Exception exc)
					{
						DialogResult = DialogResult.Cancel;
						//logger.WriteLine("error executing work", exc);
						logger.WriteLine(exc.Message, exc);
					}

					Close();
				});
			}
		}


		/// <summary>
		/// Needed after calling base.Show()
		/// </summary>
		/// <param name="e"></param>
		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (Visible)
			{
				TopMost = false;
				TopMost = true;
			}
		}


		private void Tick(object sender, EventArgs e)
		{
			if (source.Token.IsCancellationRequested)
			{
				timer.Stop();
				DialogResult = DialogResult.OK;
				Close();
				return;
			}

			if (InvokeRequired)
			{
				Invoke(new Action(() => Tick(sender, e)));
			}

			Increment();

			if (progressBar.Value >= progressBar.Maximum)
			{
				timer.Stop();
				logger.WriteLine($"progress timed out after {progressBar.Maximum} seconds");
				source.Cancel();
				DialogResult = DialogResult.Abort;
			}
		}


		private void Cancel(object sender, EventArgs e)
		{
			if (timer.Enabled)
			{
				timer.Stop();
			}

			source.Cancel();

			DialogResult = DialogResult.Cancel;
			Close();
		}


		// - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

		/// <summary>
		/// Increments the progress bar
		/// </summary>
		public void Increment()
		{
			if (Marshaled(Increment))
			{
				return;
			}

			if (progressBar.Value < progressBar.Maximum)
			{
				progressBar.Value++;
			}
		}


		// when called from a non-UI thread, defers the action to the UI thread if the
		// handle exists, otherwise drops it; never touches the form off-thread
		private bool Marshaled(Action action)
		{
			if (!InvokeRequired)
			{
				return false;
			}

			if (IsHandleCreated && !IsDisposed)
			{
				try
				{
					BeginInvoke(action);
				}
				catch (ObjectDisposedException)
				{
					// closing/closed
				}
				catch (InvalidOperationException)
				{
					// handle no longer valid
				}
			}

			return true;
		}


		/// <summary>
		/// Sets the maximum increment value
		/// </summary>
		public void SetMaximum(int value)
		{
			progressBar.Maximum = value;
			progressBar.Value = 0;
		}


		/// <summary>
		/// Sets the message displayed
		/// </summary>
		public void SetMessage(string value)
		{
			if (Marshaled(() => SetMessage(value)))
			{
				return;
			}

			messageLabel.Text = value;
			messageLabel.Refresh();
		}


		/// <summary>
		/// Shows a hint at the bottom left of the dialog, centered vertically on the cancel button
		/// </summary>
		public void SetHint(string value)
		{
			if (Marshaled(() => SetHint(value)))
			{
				return;
			}

			hintLabel.Text = value;
			hintLabel.Left = messageLabel.Left;
			hintLabel.Top = cancelButton.Top + ((cancelButton.Height - hintLabel.Height) / 2);
			hintLabel.Visible = !string.IsNullOrEmpty(value);
		}


		/// <summary>
		/// Starts the second countdown timer, up to Maximum seconds.
		/// If Maximum seconds ellapse then the dialog is closed and DialogResult is set to Abort.
		/// </summary>
		public void StartTimer()
		{
			timer.Start();
		}


		/// <summary>
		/// Closes the dialog, marshaling onto the dialog's own thread first if needed. The
		/// "execute action" constructor drives its action from a ThreadPool thread with no
		/// SynchronizationContext, so a consumer's Close() call (typically from a finally
		/// block once its background work completes) can otherwise arrive here off the UI
		/// thread - which then runs OnFormClosed/ModelessClosed (and any MoreMessageBox it
		/// triggers, e.g. CopyFolderCommand.ReportResult) off-thread too, with undefined
		/// results, including the dialog silently failing to appear.
		/// </summary>
		public new void Close()
		{
			if (InvokeRequired)
			{
				try
				{
					Invoke((Action)Close);
				}
				catch (ObjectDisposedException)
				{
					// already closing/closed
				}
				catch (InvalidOperationException)
				{
					// handle not created, or no longer valid
				}

				return;
			}

			base.Close();
		}
	}
}
