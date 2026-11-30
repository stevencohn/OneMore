//************************************************************************************************
// Copyright © 2016 Steven M Cohn. All rights reserved.
//************************************************************************************************

#pragma warning disable S3265 // Non-flags enums should not be used in bitwise operations
#pragma warning disable S3881 // IDisposable should be implemented correctly
#pragma warning disable S2583 // Conditionally executed code should be reachable

#define xVerboseDispose

namespace River.OneMoreAddIn
{
	using Microsoft.Office.Interop.OneNote;
	using Newtonsoft.Json;
	using River.OneMoreAddIn.Models;
	using System;
	using System.Collections.Generic;
	using System.Diagnostics;
	using System.IO;
	using System.Linq;
	using System.Runtime.InteropServices;
	using System.Text;
	using System.Text.RegularExpressions;
	using System.Threading;
	using System.Threading.Tasks;
	using System.Xml;
	using System.Xml.Linq;
	using System.Xml.Schema;
	using Forms = System.Windows.Forms;
	using Resx = Properties.Resources;


	/// <summary>
	/// Wraps the OneNote interop API
	/// </summary>
	/// <see cref="https://docs.microsoft.com/en-us/office/client-developer/onenote/application-interface-onenote"/>
	internal class OneNote : IAsyncDisposable, IDisposable
	{
		public enum ExportFormat
		{
			EMF = PublishFormat.pfEMF,
			HTML = PublishFormat.pfHTML,
			MHTML = PublishFormat.pfMHTML,
			OneNote = PublishFormat.pfOneNote,
			OneNote2007 = PublishFormat.pfOneNote2007,
			OneNotePackage = PublishFormat.pfOneNotePackage,
			PDF = PublishFormat.pfPDF,
			Word = PublishFormat.pfWord,
			XPS = PublishFormat.pfXPS,
			XML = 1000,
			Markdown = 1001
		}

		public enum NodeType
		{
			Notebook = HierarchyElement.heNotebooks,
			SectionGroup = HierarchyElement.heSectionGroups,
			Section = HierarchyElement.heSections,
			Page = HierarchyElement.hePages
		}

		public enum PageDetail
		{
			All = PageInfo.piAll,
			Basic = PageInfo.piBasic,
			BinaryData = PageInfo.piBinaryData,
			BinaryDataFileType = PageInfo.piBinaryDataFileType,
			BinaryDataSelection = PageInfo.piBinaryDataSelection,
			FileType = PageInfo.piFileType,
			Selection = PageInfo.piSelection,
			SelectionFileType = PageInfo.piSelectionFileType
		}

		public enum Scope
		{
			Children = HierarchyScope.hsChildren,
			Notebooks = HierarchyScope.hsNotebooks,
			Pages = HierarchyScope.hsPages,
			Sections = HierarchyScope.hsSections,
			Self = HierarchyScope.hsSelf,
			SectionGroups = 100,

			/// <summary>
			/// SelectLocation only: lets the user navigate down to and pick any container -
			/// a Notebook, SectionGroup, or Section - unlike Scope.Sections (Sections only)
			/// or Scope.SectionGroups (Notebooks/SectionGroups only, no drilling into a
			/// Section). Used by CompareCommand, which accepts any of the three as either
			/// side of a hierarchy comparison.
			/// </summary>
			Containers = 101
		}

		public class HierarchyInfo
		{
			public string PageId;       // ID of page if this is a page
			public string TitleId;      // ID of page title OE if not a quick note
			public string SectionId;    // immediate owner regardless of depth (e.g. SectionGroups)
			public string NotebookId;   // ID of owning notebook
			public string Name;         // name of object
			public string Path;         // full path including name
			public string Link;         // onenote: hyperlink to object
			public string Color;        // node color
			public int Size;            // size in bytes of page
			public long Visited;        // last time visited in ms
			public string ObjectId;     // ID of specific paragraph, if this is a paragraph reference
			public List<string> SectionGroups = new();  // ancestor section group names, outermost first
		}

		public class HierarchyNode
		{
			public string Id;
			public NodeType NodeType;
			public string Name;
			public string Link;
		}

		public class HyperlinkInfo
		{
			public string PageID;       // pageID
			public string SectionID;    // objectID
			public string HyperID;      // hyperlink section-id or page-id
			public string Name;         // section or page name
			public string Path;         // relative path within current scope (section, notebook)
			public string FullPath;     // full notebook-rooted path
			public string Uri;          // onenote:blah hyperlink
		}

		public const string Prefix = "one";

		private const int MinMaxInclusiveHResult = -2146231999;
		private const int ObjectDoesNotExist = -2147213292;

		private const string SchemaNamespace =
			"http://schemas.microsoft.com/office/onenote/2013/onenote";

		// compiled once and shared; safe for concurrent validation
		private static readonly Lazy<XmlSchemaSet> schemaSet = new(BuildSchemaSet);

		private IApplication onenote;
		private bool disposed = false;
		private bool telemetryFlushed = false;
		private readonly ILogger logger;

		private int updateCount;
		private long updateElapsedMs;
		private long updateBytes;
		private long updateMaxMs;
		private long updateMaxBytes;


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Constructors...

		/// <summary>
		/// Initialize a new wrapper
		/// </summary>
		public OneNote()
		{
			onenote = ApplicationFactory.CreateApplication();
			logger = Logger.Current;
		}


		/// <summary>
		/// Initialize a new wrapper and return the current page
		/// </summary>
		/// <param name="page">The current Page</param>
		/// <param name="ns">The namespace of the current page</param>
		/// <param name="detail">The desired verbosity of the XML</param>
		public OneNote(out Page page, out XNamespace ns, PageDetail detail = PageDetail.Selection)
			: this()
		{
			// page may be null if in an empty section
			page = Task.Run(async () => { return await GetPage(detail); }).Result;
			ns = page?.Namespace;
		}


		#region Lifecycle
		public void Dispose()
		{
			FlushUpdateTelemetry();
			Dispose(disposing: true);
			// DO NOT call this otherwise OneNote will not shutdown properly
			//GC.SuppressFinalize(this);
		}


		public async ValueTask DisposeAsync()
		{
			FlushUpdateTelemetry();
			await DisposeAsyncCore().ConfigureAwait(false);
			Dispose(disposing: true);

			// DO NOT call this otherwise OneNote will not shutdown properly
			GC.SuppressFinalize(this);
		}


		private void FlushUpdateTelemetry()
		{
			if (telemetryFlushed || updateCount == 0)
			{
				return;
			}

			telemetryFlushed = true;
			OneNoteExtensions.ReportUpdateTelemetry(
				updateCount, updateElapsedMs, updateBytes, updateMaxMs, updateMaxBytes);
		}


		protected virtual void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (!disposed)
				{
#if VerboseDispose
					var stack = new StackTrace(true);
					var trace = stack.GetFrames().Skip(1).Aggregate(string.Empty, (a, b) =>
					{
						var filename = b.GetFileName();
						return string.IsNullOrWhiteSpace(filename) ? a :
							$"{a} << {Path.GetFileNameWithoutExtension(filename)}:" +
							$"{b.GetFileLineNumber()}/{b.GetMethod().Name}";
					});

					logger.WriteLine($"OneNote.Dispose{trace}");
#endif
					if (onenote is not null)
					{
						try
						{
							if (Marshal.IsComObject(onenote))
								Marshal.ReleaseComObject(onenote);
						}
						catch (Exception exc)
						{
							logger.WriteLine("error releasing onenote", exc);
						}
						finally
						{
							onenote = null;
						}
					}
#if VerboseDispose
					logger.WriteLine($"OneNote.Dispose{trace}");
#endif
					disposed = true;
				}
			}
		}


		protected virtual async ValueTask DisposeAsyncCore()
		{
			await Task.Yield();
		}
		#endregion Lifecycle


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Properties

		/// <summary>
		/// Gets the currently viewed page ID
		/// </summary>
		public string CurrentPageId => WithCurrentWindow(w => w.CurrentPageId, null);


		/// <summary>
		/// Gets the currently viewed section ID
		/// </summary>
		public string CurrentSectionId => WithCurrentWindow(w => w.CurrentSectionId, null);


		/// <summary>
		/// Gets the currently viewed notebook ID
		/// </summary>
		public string CurrentNotebookId => WithCurrentWindow(w => w.CurrentNotebookId, null);


		/// <summary>
		/// Gets the ID of the section group containing the currently viewed section, or null
		/// if the current section sits directly under the notebook root
		/// </summary>
		public string CurrentSectionGroupId => WithCurrentWindow(w => w.CurrentSectionGroupId, null);


		/// <summary>
		/// Gets or sets whether exceptions are allowed to fall through back to caller or
		/// are caught and reported by this class. This is a special case for some consumers
		/// who wish to handle certain exceptions themselves to serve data management.
		/// </summary>
		public bool FallThrough { get; set; }


		/// <summary>
		/// Gets the active OneNote window as a Win32WindowHandle that can be passed as
		/// the owner parameter to MoreMessageBox Show methods.
		/// </summary>
		/// <remarks>
		/// Must resolve to the top-level frame, not the raw COM Window.WindowHandle (which
		/// can be an inner pane - see GetTopLevelWindow). A dialog owned by a non-top-level
		/// HWND has no properly defined Win32 owner/owned relationship, so when OneNote's
		/// real top-level frame later reclaims activation - e.g. once its UI thread catches
		/// up after a long run of COM calls from a background copy/import - Windows tears
		/// the "owned" dialog down instead of protecting it, closing it before the user ever
		/// sees it (no FormClosing, just a bare HandleDestroyed).
		/// </remarks>
		public Win32WindowHandle OwnerWindow =>
			new(GetTopLevelWindow(WithCurrentWindow(w => (IntPtr)w.WindowHandle, IntPtr.Zero)));


		/// <summary>
		/// Gets the Win32 Window associated with the current window's handle
		/// </summary>
		public Forms.IWin32Window Window => Forms.Control.FromHandle(WindowHandle);


		/// <summary>
		/// Gets the number of open OneNote windows
		/// </summary>
		public int WindowCount
		{
			get
			{
				var windows = onenote.Windows;
				try { return (int)windows.Count; }
				finally
				{
					if (Marshal.IsComObject(windows))
						Marshal.ReleaseComObject(windows);
				}
			}
		}


		/// <summary>
		/// Gets the handle of the current window
		/// </summary>
		public IntPtr WindowHandle =>
			WithCurrentWindow(w => (IntPtr)w.WindowHandle, IntPtr.Zero);


		// Reads a property from the current Window, explicitly releasing the intermediate
		// Windows collection and Window RCWs rather than waiting for GC. Finalizer-driven
		// release of these proxies under the dllhost MTA can stall OneNote.
		private T WithCurrentWindow<T>(Func<Window, T> reader, T fallback)
		{
			if (onenote is null)
			{
				return fallback;
			}

			Windows windows;
			try
			{
				windows = onenote.Windows;
			}
			catch (COMException exc)
			{
				logger.WriteLine($"cannot read Windows collection ({exc.ErrorCode:X})", exc);
				return fallback;
			}

			try
			{
				var window = windows.CurrentWindow;
				try
				{
					return window is null ? fallback : reader(window);
				}
				catch (COMException exc)
				{
					logger.WriteLine($"cannot read Window property ({exc.ErrorCode:X})", exc);
					return fallback;
				}
				finally
				{
					if (window is not null && Marshal.IsComObject(window))
						Marshal.ReleaseComObject(window);
				}
			}
			finally
			{
				if (Marshal.IsComObject(windows))
					Marshal.ReleaseComObject(windows);
			}
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =

		/// <summary>
		/// Invoke an action with retry
		/// </summary>
		/// <param name="work">The action to invoke</param>
		public async Task<bool> InvokeWithRetry(Action work)
		{
			int retries = 0;

			try
			{
				while (retries < 3)
				{
					try
					{
						work();

						if (retries > 0)
						{
							logger.WriteLine($"completed successfully after {retries} retries");
						}

						retries = int.MaxValue;
					}
					catch (InvalidComObjectException exc)
					{
						retries++;
						var ms = 250 * retries;
						logger.WriteLine(
							$"invalid COM object error, (HResult {exc.HResult:X}), " +
							$"retrying in {ms}ms with new Application object", exc);

						ReplaceApplication();
						await Task.Delay(ms);
					}
					catch (COMException exc)
					{
						retries++;
						var ms = 250 * retries;

						if ((uint)exc.HResult == ErrorCodes.hrXmlIsInvalid)
						{
							logger.WriteLine("0x80042001 The XML is invalid, aborting retries");
							return false;
						}
						else if ((uint)exc.HResult == ErrorCodes.hrRpcFailed2)
						{
							// can happen if a paragraph is linked to another paragraph but
							// the first paragraph contains an equation; OneNote API defect!
							logger.WriteLine("RPC error due to bad XML schema, aborting retries");
							return false;
						}
						else if ((uint)exc.HResult == ErrorCodes.hrObjectMissing)
						{
							// the target page/section/notebook no longer exists; retrying
							// won't help so fail immediately instead of three times over
							logger.WriteLine("0x80042014 the object does not exist, aborting retries");
							return false;
						}
						else if (
							(uint)exc.HResult == ErrorCodes.hrRpcFailed ||
							(uint)exc.HResult == ErrorCodes.hrRpcUnavailable)
						{
							// add extra time for new RPC connection to bind
							ms += 250;
							logger.WriteLine($"RPC error, retrying in {ms}ms", exc);
						}
						else
						{
							// this will include hrCOMBusy
							var desc = $"{exc.ErrorCode:X} {ErrorCodes.GetDescription(exc.ErrorCode)}";
							logger.WriteLine(
								$"error {desc} (HResult {exc.HResult:X}), " +
								$"retyring in {ms}ms with new Application object");
						}

						ReplaceApplication();
						await Task.Delay(ms);
					}
					// cancellation tokens will cause ThreadAbort which is normal
					catch (Exception exc) when (exc is not ThreadAbortException)
					{
						logger.WriteLine("error invoking action, aborting retries", exc);
						return false;
					}
				}
			}
			catch (Exception exc) when (exc is not ThreadAbortException)
			{
				logger.WriteLine("error recovering from failure while invoking action", exc);
				return false;
			}

			return retries == int.MaxValue;
		}


		// Release the current Application RCW before allocating a replacement so the
		// old proxy does not linger until GC. The old proxy may already be in a bad
		// state (that is why we are retrying), so swallow any release errors.
		private void ReplaceApplication()
		{
			if (onenote is not null)
			{
				try
				{
					if (Marshal.IsComObject(onenote))
						Marshal.FinalReleaseComObject(onenote);
				}
				catch (Exception exc) { logger.WriteLine("error releasing onenote in retry", exc); }
			}

			onenote = ApplicationFactory.CreateApplication();
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Create...

		/// <summary>
		/// Creates a new page in the specified section
		/// </summary>
		/// <param name="sectionId">The section to contain the new page</param>
		/// <param name="pageId">The ID of the new page</param>
		public void CreatePage(string sectionId, out string pageId)
		{
			onenote.CreateNewPage(sectionId, out pageId);
		}


		/// <summary>
		/// Create a new child page of the given parent page.
		/// </summary>
		/// <param name="parent"></param>
		/// <param name="title"></param>
		/// <returns></returns>
		public async Task<Page> CreateChildPage(Page parent, string title)
		{
			var section = await GetSection();
			var sectionId = section.Attribute("ID").Value;

			CreatePage(sectionId, out var pageId);
			var page = await GetPage(pageId);

			if (parent != null)
			{
				// get current section again after new page is created
				section = await GetSection();

				var parentElement = section.Elements(parent.Namespace + "Page")
					.First(e => e.Attribute("ID").Value == parent.PageId);

				var childElement = section.Elements(parent.Namespace + "Page")
					.First(e => e.Attribute("ID").Value == pageId);

				if (childElement != parentElement.NextNode)
				{
					// move new page immediately after its original in the section
					childElement.Remove();
					parentElement.AddAfterSelf(childElement);
				}

				parentElement.GetAttributeValue("pageLevel", out var level, 1);
				var pageLevel = (level + 1).ToString();

				// must set level on the hierarchy entry and on the page itself
				childElement.SetAttributeValue("pageLevel", pageLevel);
				page.Root.SetAttributeValue("pageLevel", pageLevel);

				UpdateHierarchy(section);
			}

			page.Title = title;
			return page;
		}


		/// <summary>
		/// Creates multiple new child pages of the given parent page in a single batch.
		/// Equivalent to calling CreateChildPage once per title, but the section hierarchy
		/// is only re-fetched and re-written once for the whole batch instead of once per
		/// page, avoiding O(n) full-hierarchy round trips when creating many pages at once
		/// (e.g. bulk import). Each page is inserted immediately after the parent, so - as
		/// with CreateChildPage - callers wanting ascending title order must reverse their
		/// input first.
		/// </summary>
		/// <param name="parent">The page to become the parent of every new page</param>
		/// <param name="titles">The title of each new child page to create, in insertion order</param>
		/// <returns>The newly created pages, in the same order as titles</returns>
		public async Task<List<Page>> CreateChildPages(Page parent, IEnumerable<string> titles)
		{
			var section = await GetSection();
			var sectionId = section.Attribute("ID").Value;

			var pages = new List<Page>();
			foreach (var title in titles)
			{
				CreatePage(sectionId, out var pageId);
				var page = await GetPage(pageId);
				page.Title = title;
				pages.Add(page);
			}

			if (parent != null && pages.Count > 0)
			{
				// get current section again now that every new page has been created
				section = await GetSection();

				var parentElement = section.Elements(parent.Namespace + "Page")
					.First(e => e.Attribute("ID").Value == parent.PageId);

				parentElement.GetAttributeValue("pageLevel", out var level, 1);
				var pageLevel = (level + 1).ToString();

				foreach (var page in pages)
				{
					var childElement = section.Elements(parent.Namespace + "Page")
						.First(e => e.Attribute("ID").Value == page.PageId);

					if (childElement != parentElement.NextNode)
					{
						// move new page immediately after its parent in the section
						childElement.Remove();
						parentElement.AddAfterSelf(childElement);
					}

					// must set level on the hierarchy entry and on the page itself
					childElement.SetAttributeValue("pageLevel", pageLevel);
					page.Root.SetAttributeValue("pageLevel", pageLevel);
				}

				UpdateHierarchy(section);
			}

			return pages;
		}


		/// <summary>
		/// Create a new section in the current notebook immediately after the open section
		/// </summary>
		/// <param name="name">The name of the new section</param>
		/// <returns>The Section element</returns>
		public async Task<XElement> CreateSection(string name)
		{
			// find the current section in this notebook (may be in section group)
			var notebook = await GetNotebook();
			var ns = GetNamespace(notebook);
			var current = notebook.Descendants(ns + "Section")
				.FirstOrDefault(e => e.Attribute("isCurrentlyViewed")?.Value == "true");

			XElement parent;
			var sectionIds = new List<string>();

			var section = new XElement(ns + "Section", new XAttribute("name", name));

			if (current == null)
			{
				// add first section to notebook
				notebook.Add(section);
				parent = notebook;
			}
			else
			{
				// get the parent of the current section (may be the notebook or a section group)
				// so we will then only update that parent rather than the entire hierarchy
				parent = current.Parent;

				// collect all section IDs for comparison
				sectionIds = parent.Elements(ns + "Section")
					.Where(e => e.Attribute("isRecycleBin") == null &&
								e.Attribute("isInRecycleBin") == null)
					.Attributes("ID").Select(a => a.Value).ToList();

				// add the new section (won't know the ID yet)
				current.AddAfterSelf(section);
			}

			// udpate the notebook or section group
			UpdateHierarchy(parent);

			// get the parent again so we can find the new section ID
			onenote.GetHierarchy(
				parent.Attribute("ID").Value,
				HierarchyScope.hsSections, out var xml, XMLSchema.xs2013);

			parent = XElement.Parse(xml);

			// compare the new parent with old section IDs to find the new ID
			section = parent.Elements(ns + "Section")
				.Where(e => e.Attribute("isRecycleBin") == null &&
							e.Attribute("isInRecycleBin") == null)
				.FirstOrDefault(e => !sectionIds.Contains(e.Attribute("ID").Value));

			return section;
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Get...

		/// <summary>
		/// Get the screen coord bounds of the active OneNote window as a Drawing Rectangle.
		/// </summary>
		/// <returns>The bounds expressed as a Rectangle</returns>
		public System.Drawing.Rectangle GetCurrentMainWindowBounds()
		{
			var handle = GetTopLevelWindow(WithCurrentWindow(w => (IntPtr)w.WindowHandle, IntPtr.Zero));

			var r = new Native.Rectangle();
			Native.GetWindowRect(handle, ref r);
			return new System.Drawing.Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
		}


		/// <summary>
		/// The OneNote COM Window.WindowHandle is not guaranteed to be the top-level frame -
		/// it can be an inner pane - so GetWindowRect/SetWindowPos/ShowWindow against it can
		/// silently affect the wrong window. Walk up GetParent until there is no parent left.
		/// </summary>
		private static IntPtr GetTopLevelWindow(IntPtr handle)
		{
			var parent = handle;
			while (parent != IntPtr.Zero)
			{
				parent = Native.GetParent(handle);
				if (parent != IntPtr.Zero)
				{
					handle = parent;
				}
			}

			return handle;
		}


		/// <summary>
		/// Get the known paths used by OneNote; this is for diagnostic logging
		/// </summary>
		/// <returns></returns>
		public (string backupFolder, string defaultFolder, string unfiledFolder) GetFolders()
		{
			onenote.GetSpecialLocation(SpecialLocation.slBackUpFolder, out var backupFolder);
			onenote.GetSpecialLocation(SpecialLocation.slDefaultNotebookFolder, out var defaultFolder);
			onenote.GetSpecialLocation(SpecialLocation.slUnfiledNotesSection, out var unfiledFolder);
			return (backupFolder, defaultFolder, unfiledFolder);
		}


		/// <summary>
		/// 
		/// </summary>
		/// <param name="nodeId"></param>
		/// <returns></returns>
		public HierarchyNode GetHierarchyNode(string nodeId)
		{
			try
			{
				onenote.GetHierarchy(nodeId, HierarchyScope.hsSelf, out var xml, XMLSchema.xs2013);
				var x = XElement.Parse(xml);

				if (Enum.TryParse(x.Name.LocalName, out NodeType type))
				{
					return new HierarchyNode
					{
						Id = nodeId,
						NodeType = type,
						Name = x.Attribute("name").Value,
						Link = GetHyperlink(nodeId, string.Empty)
					};
				}
			}
			catch (COMException exc) when ((uint)exc.ErrorCode == ErrorCodes.hrObjectMissing)
			{
				logger.WriteLine($"could not find nodeID {nameof(GetHierarchyNode)}({nodeId})");
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error getting hierarchy for node {nodeId}", exc);
			}

			return null;
		}


		/// <summary>
		/// Gets a onenote:hyperlink to an object on the specified page
		/// </summary>
		/// <param name="pageId">The ID of a page</param>
		/// <param name="objectId">
		/// The ID of an object on the page or string.Empty to link to the page itself
		/// </param>
		/// <returns></returns>
		public string GetHyperlink(string pageId, string objectId)
		{
			try
			{
				onenote.GetHyperlinkToObject(pageId, objectId, out var hyperlink);
				return hyperlink.SafeUrlEncode();
			}
			catch (Exception exc)
			{
				if (exc.HResult == ObjectDoesNotExist)
				{
					// objectIDs are ephemeral, generated on-the-fly from the current machine
					// so will not exist when viewing the same page on a different machine;
					// they are consistent on a single machine, probably using some hardware
					// based heuristics I presume
					logger.WriteLine("GetHyperlink, object does not exist. Possible cross-machine query");
				}
				else
				{
					logger.WriteLine("GetHyperlink error", exc);
					return null;
				}
			}

			// second try to target just page itself to work around cross-machine confusion
			if (!string.IsNullOrEmpty(objectId))
			{
				try
				{
					onenote.GetHyperlinkToObject(pageId, string.Empty, out var hyperlink);
					logger.WriteLine(
						$"GetHyperlink, falling back to page-only link for object {objectId} on page {pageId}");
					return hyperlink.SafeUrlEncode();
				}
				catch (Exception exc)
				{
					if (exc.HResult == ObjectDoesNotExist)
					{
						logger.WriteLine("GetHyperlink, object does not exist. Second try failed");
						return null;
					}

					logger.WriteLine("GetHyperlink error", exc);
				}
			}

			return null;
		}


		/// <summary>
		/// Gets a onenote:hyperlink to the specified page, retrying on COM failure.
		/// Use this instead of GetHyperlink when calling in a loop (e.g. bulk map building)
		/// where a stale RCW would otherwise silently drop entries.
		/// If objectId is supplied and fails (e.g. the clipboard object-id GUID may not match
		/// the page-content objectID format), falls back to the page-level link automatically.
		/// </summary>
		internal async Task<string> GetHyperlinkWithRetry(string pageId, string objectId)
		{
			string hyperlink = null;

			await InvokeWithRetry(() =>
			{
				onenote.GetHyperlinkToObject(pageId,
					string.IsNullOrEmpty(objectId) ? string.Empty : objectId,
					out hyperlink);
			});

			if (hyperlink is null && !string.IsNullOrEmpty(objectId))
			{
				// Object-specific call failed (ID format mismatch or object missing);
				// fall back to page-level link with a fresh retry cycle.
				await InvokeWithRetry(() =>
				{
					onenote.GetHyperlinkToObject(pageId, string.Empty, out hyperlink);
				});
			}

			return hyperlink?.SafeUrlEncode();
		}


		/// <summary>
		/// Gets a onenote:hyperlink for a specific object on a page using the page XML
		/// objectID (attribute format). Uses COM retry but no page-level fallback, so
		/// null means the object could not be linked. Used to map XML objectIDs to their
		/// URI form for reverse-lookup of clipboard paragraph links.
		/// </summary>
		internal async Task<string> GetObjectHyperlink(string pageId, string objectId)
		{
			string hyperlink = null;
			await InvokeWithRetry(() =>
			{
				onenote.GetHyperlinkToObject(pageId, objectId, out hyperlink);
			});
			return hyperlink?.SafeUrlEncode();
		}


		/// <summary>
		/// Gets a Web hyperlink to an object on the specified hierarchy object
		/// </summary>
		/// <param name="hierarchyID">The ID of a notebook, section, or page</param>
		/// <param name="objectId">
		/// The ID of an object on the page or string.Empty to link to the page itself
		/// </param>
		/// <returns></returns>
		public string GetWebHyperlink(string hierarchyID, string objectId)
		{
			try
			{
				onenote.GetWebHyperlinkToObject(hierarchyID, objectId, out var hyperlink);
				return hyperlink.SafeUrlEncode();
			}
			catch (Exception exc)
			{
				if (exc.HResult == ObjectDoesNotExist)
				{
					// objectIDs are ephemeral, generated on-the-fly from the current machine
					// so will not exist when viewing the same page on a different machine;
					// they are consistent on a single machine, probably using some hardware
					// based heuristics I presume
					logger.WriteLine("GetWebHyperlink, object does not exist. Possible cross-machine query");
					return null;
				}

				logger.WriteLine("GetWebHyperlink error", exc);
				return null;
			}
		}


		/// <summary>
		/// Gets the OneNote namespace for the given element
		/// </summary>
		/// <param name="element"></param>
		/// <returns></returns>
		public XNamespace GetNamespace(XElement element)
		{
			return element.GetNamespaceOfPrefix(Prefix);
		}


		/// <summary>
		/// Gets the current notebook with a hierarchy of sections
		/// </summary>
		/// <returns>A Notebook element with Section children</returns>
		public async Task<XElement> GetNotebook(Scope scope = Scope.Sections)
		{
			return await GetNotebook(CurrentNotebookId, scope);
		}


		/// <summary>
		/// Get the spcified notebook with a hierarchy of sections
		/// </summary>
		/// <param name="id">The ID of the notebook</param>
		/// <returns>A Notebook element with Section children</returns>
		public async Task<XElement> GetNotebook(string id, Scope scope = Scope.Sections)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}

			XElement root = null;

			await InvokeWithRetry(() =>
			{
				onenote.GetHierarchy(id, (HierarchyScope)scope, out var xml, XMLSchema.xs2013);
				if (!string.IsNullOrEmpty(xml))
				{
					root = XElement.Parse(xml);
				}
			});

			return root;
		}


		/// <summary>
		/// Gets a root note containing Notebook elements
		/// </summary>
		/// <returns>A Notebooks element with Notebook children</returns>
		public async Task<XElement> GetNotebooks(Scope scope = Scope.Notebooks)
		{
			XElement root = null;

			await InvokeWithRetry(() =>
			{
				onenote.GetHierarchy(
					string.Empty, (HierarchyScope)scope, out var xml, XMLSchema.xs2013);

				if (!string.IsNullOrEmpty(xml))
				{
					root = XElement.Parse(xml);
				}
			});

			return root;
		}


		/// <summary>
		/// Gets the immediate child hierarchy nodes for the given parent and scope; used to
		/// populate "sibling" pickers such as the WhereAmI breadcrumb dropdowns.
		/// </summary>
		/// <param name="parentId">
		/// The ID of the parent object, or string.Empty for the root when scope is Notebooks
		/// </param>
		/// <param name="scope">
		/// Scope.Children returns the immediate children of parentId (a mix of node types,
		/// mirroring whatever OneNote nests directly under that parent). Scope.Notebooks
		/// returns all open notebooks (parentId is ignored).
		/// </param>
		/// <returns>A list of matching hierarchy nodes</returns>
		public async Task<List<HierarchyNode>> GetScopedNodes(string parentId, Scope scope)
		{
			XElement root = null;

			await InvokeWithRetry(() =>
			{
				onenote.GetHierarchy(
					parentId ?? string.Empty, (HierarchyScope)scope, out var xml, XMLSchema.xs2013);

				if (!string.IsNullOrEmpty(xml))
				{
					root = XElement.Parse(xml);
				}
			});

			var nodes = new List<HierarchyNode>();
			if (root is null)
			{
				return nodes;
			}

			foreach (var element in root.Elements())
			{
				// exclude the Deleted Notes / OneNote_RecycleBin section group, its Deleted
				// Pages section, and anything nested within either of them
				if (element.Attribute("isRecycleBin") is not null ||
					element.Attribute("isInRecycleBin") is not null)
				{
					continue;
				}

				if (!Enum.TryParse(element.Name.LocalName, out NodeType type))
				{
					continue;
				}

				var id = element.Attribute("ID")?.Value;
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}

				// Link is intentionally left unset: callers navigate by ID (onenote.NavigateTo
				// accepts any hierarchy ID directly), which avoids both the per-item
				// GetHyperlinkToObject COM round-trip and the local-notebook hyperlink
				// construction that can fail for file-system paths that aren't cloud-hosted
				nodes.Add(new HierarchyNode
				{
					Id = id,
					NodeType = type,
					Name = element.Attribute("name")?.Value
				});
			}

			return nodes;
		}


		/// <summary>
		/// Gets the current page.
		/// </summary>
		/// <param name="detail">The desired verbosity of the XML</param>
		/// <returns>A Page containing the root XML of the page</returns>
		public async Task<Page> GetPage(PageDetail detail = PageDetail.Selection)
		{
			return await GetPage(CurrentPageId, detail);
		}


		/// <summary>
		/// Gets the specified page.
		/// </summary>
		/// <param name="pageId">The unique ID of the page</param>
		/// <param name="detail">The desired verbosity of the XML</param>
		/// <returns>A Page containing the root XML of the page</returns>
		public async Task<Page> GetPage(string pageId, PageDetail detail = PageDetail.All)
		{
			if (string.IsNullOrEmpty(pageId))
			{
				return null;
			}

			try
			{
				string xml = null;
				var success = await InvokeWithRetry(() =>
				{
					onenote.GetPageContent(pageId, out xml, (PageInfo)detail, XMLSchema.xs2013);
				});

				if (success && !string.IsNullOrEmpty(xml))
				{
					return new Page(XElement.Parse(xml));
				}
			}
			catch (Exception exc) when (exc is not ThreadAbortException)
			{
				if (FallThrough)
				{
					throw;
				}

				logger.WriteLine($"error getting page {pageId}", exc);
			}

			return null;
		}


		/// <summary>
		/// Gets the raw Base64 value of the specified binary item on the page
		/// as specified by its callback ID.
		/// </summary>
		/// <param name="pageId">The unique ID of the page</param>
		/// <param name="callbackId">The callback ID of the object to retreive</param>
		/// <returns>A string specifying the Base64 value of the object</returns>
		public string GetPageContent(string pageId, string callbackId)
		{
			if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(callbackId))
			{
				return null;
			}

			try
			{
				onenote.GetBinaryPageContent(pageId, callbackId, out string base64);
				return base64;
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error getting content p:{pageId} c:{callbackId}", exc);
			}

			return null;
		}


		/// <summary>
		/// Gets the raw XML of the specified page.
		/// </summary>
		/// <param name="pageId">The unique ID of the page</param>
		/// <param name="detail">The desired verbosity of the XML</param>
		/// <returns>A string specifying the root XML of the page</returns>
		public string GetPageXml(string pageId, PageDetail detail = PageDetail.Basic)
		{
			if (string.IsNullOrEmpty(pageId))
			{
				return null;
			}

			try
			{
				onenote.GetPageContent(pageId, out var xml, (PageInfo)detail, XMLSchema.xs2013);
				return xml;
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error getting page XML {pageId}", exc);
			}

			return null;
		}


		/// <summary>
		/// Gets the name, hierarchy path, and OneNote hyperlink to the current page;
		/// used to build up Favorites
		/// </summary>
		/// <returns></returns>
		public async Task<HierarchyInfo> GetPageInfo(string pageId = null, bool sized = false)
		{
			pageId ??= CurrentPageId;

			var page = await GetPage(pageId, sized ? PageDetail.BinaryData : PageDetail.Basic);
			if (page == null)
			{
				return null;
			}

			var info = new HierarchyInfo
			{
				PageId = pageId,
				TitleId = page.TitleID,
				Name = page.Root.Attribute("name")?.Value,
				Link = await GetHyperlinkWithRetry(page.PageId, string.Empty)
			};

			if (sized)
			{
				info.Size = page.Root.ToString(SaveOptions.DisableFormatting).Length;
			}

			var hinfo = GetPageHierarchyInfo(page.PageId);
			info.NotebookId = hinfo.NotebookId;
			info.SectionId = hinfo.SectionId;
			info.Color = hinfo.Color;
			info.Path = $"{hinfo.Path}/{info.Name}";

			return info;
		}


		/// <summary>
		/// Gets the notebook, section, section color, and parent hierarchy path of
		/// the specified page.
		/// </summary>
		/// <param name="pageId">The unique ID of the page</param>
		/// <returns>An incomplete HierarchyInfo</returns>
		public HierarchyInfo GetPageHierarchyInfo(string pageId)
		{
			var info = new HierarchyInfo();

			// parent path
			var builder = new StringBuilder();

			var id = GetParent(pageId);
			while (!string.IsNullOrEmpty(id))
			{
				onenote.GetHierarchy(id, HierarchyScope.hsSelf, out var xml, XMLSchema.xs2013);
				var parent = XElement.Parse(xml);
				var parentName = parent.Attribute("name")?.Value;

				if (parentName != null)
					builder.Insert(0, $"/{parentName}");

				if (parent.Name.LocalName == "Section" && string.IsNullOrEmpty(info.SectionId))
				{
					info.SectionId = parent.Attribute("ID").Value;
					info.Color = parent.Attribute("color")?.Value;
				}
				else if (parent.Name.LocalName == "Notebook")
				{
					info.NotebookId = parent.Attribute("ID").Value;
				}

				id = GetParent(id);
			}

			info.Path = builder.ToString();
			return info;
		}


		/// <summary>
		/// Determines whether a page ID is still valid. OneNote regenerates page IDs when a notebook
		/// is reopened and when a page is moved, so an ID that was remembered may no longer exist.
		/// A call that fails for any other reason, such as OneNote being busy, also reports false.
		/// </summary>
		/// <param name="pageId">The ID of the page to look for</param>
		public bool PageExists(string pageId)
		{
			return !string.IsNullOrEmpty(pageId) && !string.IsNullOrEmpty(GetParent(pageId));
		}


		/// <summary>
		/// Gets the IDs of all pages in the open notebooks that are deleted, i.e. the page or
		/// any of its ancestors is flagged as being in a recycle bin. Reads the whole page
		/// hierarchy with a single call, which is the scope that carries those flags reliably.
		/// </summary>
		/// <returns>A set of page IDs; empty if the hierarchy can't be read</returns>
		public HashSet<string> GetRecycledPageIds()
		{
			return GetRecycledPageIds(null, out _);
		}


		/// <summary>
		/// Gets the IDs of all deleted pages and, for deleted pages whose name is one of the
		/// given names, the page GUID of their hyperlink. A page that is deleted is moved to
		/// the recycle bin and may get a new hierarchy ID, so a remembered ID no longer finds
		/// it, but the GUID of its hyperlink survives the move.
		/// </summary>
		/// <param name="names">Names of the pages whose GUIDs are wanted, or null for none</param>
		/// <param name="guids">The upper-case page GUIDs, with braces, of the named pages</param>
		public HashSet<string> GetRecycledPageIds(ISet<string> names, out HashSet<string> guids)
		{
			var ids = new HashSet<string>();
			guids = new HashSet<string>();

			try
			{
				onenote.GetHierarchy(null, HierarchyScope.hsPages, out var xml, XMLSchema.xs2013);
				var root = XElement.Parse(xml);

				foreach (var page in root.Descendants().Where(e => e.Name.LocalName == "Page"))
				{
					var recycled = page.AncestorsAndSelf().Any(e =>
						string.Equals(e.Attribute("isRecycleBin")?.Value, "true",
							StringComparison.OrdinalIgnoreCase) ||
						string.Equals(e.Attribute("isInRecycleBin")?.Value, "true",
							StringComparison.OrdinalIgnoreCase));

					if (recycled)
					{
						var id = page.Attribute("ID")?.Value;
						if (!string.IsNullOrEmpty(id))
						{
							ids.Add(id);

							var name = page.Attribute("name")?.Value;
							if (names is not null && name is not null && names.Contains(name))
							{
								var guid = River.OneMoreAddIn.Identity.LinkGuids.PageGuid(
									GetHyperlink(id, string.Empty));

								if (guid is not null)
								{
									guids.Add(guid);
								}
							}
						}
					}
				}
			}
			catch (Exception exc)
			{
				logger.WriteLine("error reading recycled page IDs", exc);
			}

			return ids;
		}


		/// <summary>
		/// Gets the ID of the parent hierachy object that owns the specified object; used when
		/// copying/moving pages from section to section
		/// </summary>
		/// <param name="objectId">The ID of the object whose parent you want to find</param>
		/// <returns>The ID of the parent or null if not found (e.g. parent of a notebook)</returns>
		public string GetParent(string objectId)
		{
			try
			{
				onenote.GetHierarchyParent(objectId, out var parentId);
				return parentId;
			}
			catch
			{
				return null;
			}
		}


		/// <summary>
		/// Gets the full top-down ancestor chain (Notebook, any SectionGroups, Section, Page)
		/// for the given page, e.g. for the WhereAmI breadcrumb.
		/// </summary>
		/// <param name="pageId">The ID of the page, or null for the current page</param>
		/// <returns>
		/// An ordered list from the owning Notebook down to the Page itself, or null if the
		/// page could not be found (e.g. no current page)
		/// </returns>
		public async Task<List<HierarchyNode>> GetPageBreadcrumb(string pageId = null)
		{
			pageId ??= CurrentPageId;
			if (string.IsNullOrEmpty(pageId))
			{
				return null;
			}

			// hsSelf lookup avoids fetching the full page content just to get its name/link
			var page = GetHierarchyNode(pageId);
			if (page is null)
			{
				return null;
			}

			// single walk up the ancestors; collect then reverse to avoid O(n^2) inserts
			var segments = new List<HierarchyNode> { page };

			var id = GetParent(pageId);
			while (!string.IsNullOrEmpty(id))
			{
				var node = GetHierarchyNode(id);
				if (node is null)
				{
					break;
				}

				segments.Add(node);
				id = GetParent(node.Id);
			}

			segments.Reverse();
			return segments;
		}


		/// <summary>
		/// Return diagnostic information for each open OneNote window, including the
		/// visible notebook, section, page, and the screen bounds of the window.
		/// </summary>
		/// <returns></returns>
		/// <param name="detailed">False to skip the page name, bounds and thread lookups, which
		/// cost a call into OneNote and Windows per window, when only the IDs and handle are needed</param>
		public async Task<List<WindowInfo>> GetWindows(bool detailed = true)
		{
			var windows = new List<WindowInfo>();

			ulong currentHandle = 0;
			Windows currentWindows = null;
			Window currentWindow = null;
			try
			{
				currentWindows = onenote.Windows;
				currentWindow = currentWindows?.CurrentWindow;
				currentHandle = currentWindow?.WindowHandle ?? 0;
			}
			catch (COMException exc)
			{
				logger.WriteLine($"GetWindows: cannot read CurrentWindow ({exc.ErrorCode:X})", exc);
			}
			finally
			{
				if (currentWindow is not null && Marshal.IsComObject(currentWindow))
				{
					Marshal.ReleaseComObject(currentWindow);
				}
				if (currentWindows is not null && Marshal.IsComObject(currentWindows))
				{
					Marshal.ReleaseComObject(currentWindows);
				}
			}

			var allWindows = onenote.Windows;
			var e = allWindows?.GetEnumerator();
			if (e is not null)
			{
				var bounds = new Native.Rectangle();
				while (e.MoveNext())
				{
					Window window = null;
					try
					{
						window = e.Current as Window;
						if (window is null)
						{
							continue;
						}

						var rawHandle = (IntPtr)window.WindowHandle;
						var topHandle = GetTopLevelWindow(rawHandle);

						logger.Verbose(rawHandle == topHandle
							? $"GetWindows: handle {rawHandle.ToInt64():x} has no parent (already top-level)"
							: $"GetWindows: handle {rawHandle.ToInt64():x} walked up to top-level {topHandle.ToInt64():x}");

						uint threadId;
						uint processId;

						// GetWindowRect must see real physical pixels regardless of this
						// process's ambient DPI awareness, which isn't always reliably
						// per-monitor-aware; scoped tightly since this can't span an await
						// without risking a thread hop invalidating the per-thread context
						if (detailed)
						{
							using (new Native.ThreadDpiAwarenessScope(
								Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
							{
								threadId = Native.GetWindowThreadProcessId(topHandle, out processId);
								Native.GetWindowRect(topHandle, ref bounds);
							}
						}
						else
						{
							threadId = 0;
							processId = 0;
						}

						var isCurrent = window.WindowHandle == currentHandle;
						var page = detailed ? await GetPageInfo(window.CurrentPageId) : null;

						var info = new WindowInfo
						{
							IsCurrent = isCurrent,
							CurrentNotebookId = window.CurrentNotebookId,
							CurrentPageId = window.CurrentPageId,
							CurrentSectionId = window.CurrentSectionId,
							CurrentSectionGroupId = window.CurrentSectionGroupId,
							CurrentPage = page?.Path ?? string.Empty,
							DockedLocation = window.DockedLocation.ToString(),
							IsFullPageView = window.FullPageView,
							IsSideNote = window.SideNote,
							Active = window.Active,
							ProcessId = processId,
							ThreadId = threadId,
							WindowHandle = $"{topHandle.ToInt64():x}",
							Bounds = new BoundsInfo
							{
								Left = bounds.Left,
								Top = bounds.Top,
								Right = bounds.Right,
								Bottom = bounds.Bottom
							}
						};

						windows.Add(info);
					}
					catch (COMException exc)
					{
						logger.WriteLine($"GetWindows: cannot read window property ({exc.ErrorCode:X})", exc);
					}
					finally
					{
						if (window is not null && Marshal.IsComObject(window))
						{
							Marshal.ReleaseComObject(window);
						}
					}
				}

				(e as IDisposable)?.Dispose();
			}

			if (allWindows is not null && Marshal.IsComObject(allWindows))
			{
				Marshal.ReleaseComObject(allWindows);
			}

			return windows;
		}


		/// <summary>
		/// Finds the IDs of pages matching a full hierarchy path, e.g. "Notebook/Section/Page"
		/// or "Notebook/SectionGroup/Section/Page". A leading slash is tolerated and ignored.
		/// The final segment may be an asterisk (*) to return all pages in the resolved section.
		/// Note: page names or notebook names that contain forward slashes cannot be expressed
		/// in this combined form; use the three-parameter overload instead.
		/// </summary>
		/// <param name="path">
		/// Slash-separated path with at least three segments: notebook name, one or more
		/// section-group/section names, and the page name (or * for all pages) as the final segment.
		/// </param>
		/// <returns>
		/// An array of matching page IDs; empty if no match is found or the path is invalid.
		/// </returns>
		public async Task<string[]> FindPagesByPath(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return Array.Empty<string>();
			}

			var parts = path.Trim().Trim('/').Split('/');
			if (parts.Length < 3)
			{
				return Array.Empty<string>();
			}

			return await FindPagesByPath(
				parts[0],
				string.Join("/", parts.Skip(1).Take(parts.Length - 2)),
				parts[parts.Length - 1]);
		}


		/// <summary>
		/// Finds the IDs of pages in <paramref name="notebook"/> under the section identified by
		/// <paramref name="sectionPath"/> whose name matches <paramref name="pageName"/>.
		/// <paramref name="sectionPath"/> may use slashes to navigate section groups,
		/// e.g. "Group/Section". <paramref name="pageName"/> is treated as a literal page name
		/// and may itself contain forward slashes. Use <c>*</c> for <paramref name="pageName"/>
		/// to return all pages in the section.
		/// </summary>
		/// <returns>
		/// An array of matching page IDs; empty if no match is found or a parameter is invalid.
		/// </returns>
		public async Task<string[]> FindPagesByPath(string notebook, string sectionPath, string pageName)
		{
			if (string.IsNullOrWhiteSpace(notebook) || string.IsNullOrWhiteSpace(sectionPath))
			{
				return Array.Empty<string>();
			}

			// load notebook stubs (name + ID, no children).
			// When called early in the process lifetime the OneNote COM server may still be
			// initialising and return a valid but empty hierarchy; retry a few times to let it
			// finish before giving up.
			var notebooks = await GetNotebooks();
			for (int attempt = 1; attempt < 4 && (notebooks == null || !notebooks.HasElements); attempt++)
			{
				await Task.Delay(500 * attempt);
				notebooks = await GetNotebooks();
			}

			if (notebooks == null || !notebooks.HasElements)
			{
				return Array.Empty<string>();
			}

			var ns = GetNamespace(notebooks);

			var notebookElem = notebooks
				.Elements(ns + "Notebook")
				.FirstOrDefault(n => string.Equals(
					n.Attribute("name")?.Value, notebook.Trim(),
					StringComparison.InvariantCultureIgnoreCase));

			if (notebookElem == null)
			{
				return Array.Empty<string>();
			}

			var notebookId = notebookElem.Attribute("ID").Value;

			// Load the notebook's section structure (no pages yet — lighter call than hsPages).
			var notebookSections = await GetNotebook(notebookId, Scope.Sections);
			for (int attempt = 1; attempt < 4 && (notebookSections == null || !notebookSections.HasElements); attempt++)
			{
				await Task.Delay(500 * attempt);
				notebookSections = await GetNotebook(notebookId, Scope.Sections);
			}

			if (notebookSections == null || !notebookSections.HasElements)
			{
				return Array.Empty<string>();
			}

			// Walk every segment of the section path (section groups or sections) through the tree.
			// sectionPath uses '/' as a group separator (intentional), not part of any name.
			var sectionParts = sectionPath.Trim().Trim('/').Split('/');
			XElement node = notebookSections;
			foreach (var part in sectionParts)
			{
				node = node
					.Elements()
					.FirstOrDefault(e =>
						(e.Name.LocalName == "Section" || e.Name.LocalName == "SectionGroup") &&
						string.Equals(
							e.Attribute("name")?.Value, part.Trim(),
							StringComparison.InvariantCultureIgnoreCase));

				if (node == null)
				{
					return Array.Empty<string>();
				}
			}

			// node is now the target Section element — load its pages as a separate targeted call.
			var sectionId = node.Attribute("ID")?.Value;
			if (string.IsNullOrEmpty(sectionId))
			{
				return Array.Empty<string>();
			}

			var section = await GetSection(sectionId);
			if (section == null)
			{
				return Array.Empty<string>();
			}

			// pageName is never split — it is used as-is so names containing '/' work correctly.
			// Wildcard '*' returns all pages; otherwise filter to the named page.
			var pageNameTrimmed = (pageName ?? "*").Trim();
			var sectionNs = GetNamespace(section);
			var allPages = section.Elements(sectionNs + "Page").ToList();
			IEnumerable<XElement> pages = allPages;

			if (pageNameTrimmed != "*")
			{
				if (pageNameTrimmed.Contains('?'))
				{
					// '?' may be a lossy substitution for a non-ASCII character in the
					// clipboard URI (e.g. ✓ encoded to ? by Windows). Treat each '?' as
					// a single-character wildcard so the match still succeeds.
					var pattern = "^" + Regex.Escape(pageNameTrimmed).Replace(@"\?", ".") + "$";

					// the link may have dropped some illegal characters but kept others (e.g.
					// ':' dropped, '/' kept), so also compare with illegal characters removed
					// from both sides; '?' is kept as it is the wildcard
					var strippedPattern = "^" + Regex.Escape(
						StripLinkIllegalChars(pageNameTrimmed, keepWildcard: true))
						.Replace(@"\?", ".") + "$";

					pages = allPages.Where(p =>
					{
						var name = p.Attribute("name")?.Value?.Trim() ?? string.Empty;
						const RegexOptions options =
							RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

						return Regex.IsMatch(name, pattern, options)
							|| Regex.IsMatch(
								StripLinkIllegalChars(name, keepWildcard: true),
								strippedPattern, options);
					});
				}
				else
				{
					var matches = allPages.Where(p => string.Equals(
						p.Attribute("name")?.Value?.Trim(), pageNameTrimmed,
						StringComparison.InvariantCultureIgnoreCase));

					if (!matches.Any())
					{
						// OneNote's "Copy Link to Page/Paragraph" strips filesystem-illegal
						// characters (e.g. ':') from the page name it embeds in the onenote:
						// URI fragment, since that fragment doubles as a path-like locator.
						// So a title like "This: is the way" arrives here as "This is the
						// way" and never matches exactly. Not every illegal character is
						// dropped though (e.g. '/' in "06/2026" is kept), so retry comparing
						// with the same characters stripped from both sides.
						var strippedName = StripLinkIllegalChars(pageNameTrimmed);
						matches = allPages.Where(p => string.Equals(
							StripLinkIllegalChars(p.Attribute("name")?.Value?.Trim()),
							strippedName,
							StringComparison.InvariantCultureIgnoreCase));
					}

					pages = matches;
				}
			}

			return pages
				.Select(p => p.Attribute("ID")?.Value)
				.Where(id => id != null)
				.Distinct()
				.ToArray();
		}


		/// <summary>
		/// Removes filesystem-illegal characters from a page name, mirroring the
		/// sanitization OneNote itself applies when embedding a page name in a
		/// "Copy Link to Page/Paragraph" onenote: URI fragment. Used only to recover
		/// a match in <see cref="FindPagesByPath(string, string, string)"/> when the
		/// exact name comparison fails.
		/// </summary>
		private static string StripLinkIllegalChars(string name, bool keepWildcard = false) =>
			name is null
				? null
				: new string(name.Where(c =>
					(keepWildcard && c == '?') ||
					Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0).ToArray());


		/// <summary>
		/// Returns the section ID for a notebook-qualified section path such as
		/// "notebook/section" or "notebook/group/section".  Returns null if not found.
		/// </summary>
		public async Task<string> FindSectionIdByPath(string notebookName, string sectionPath)
		{
			if (string.IsNullOrWhiteSpace(notebookName) || string.IsNullOrWhiteSpace(sectionPath))
				return null;

			var notebooks = await GetNotebooks();
			for (int attempt = 1; attempt < 4 && (notebooks == null || !notebooks.HasElements); attempt++)
			{
				await Task.Delay(500 * attempt);
				notebooks = await GetNotebooks();
			}

			if (notebooks == null || !notebooks.HasElements)
				return null;

			var ns = GetNamespace(notebooks);

			var notebook = notebooks
				.Elements(ns + "Notebook")
				.FirstOrDefault(n => string.Equals(
					n.Attribute("name")?.Value, notebookName,
					StringComparison.InvariantCultureIgnoreCase));

			if (notebook == null)
				return null;

			var notebookId = notebook.Attribute("ID").Value;

			var notebookSections = await GetNotebook(notebookId, Scope.Sections);
			for (int attempt = 1; attempt < 4 && (notebookSections == null || !notebookSections.HasElements); attempt++)
			{
				await Task.Delay(500 * attempt);
				notebookSections = await GetNotebook(notebookId, Scope.Sections);
			}

			if (notebookSections == null || !notebookSections.HasElements)
				return null;

			var parts = sectionPath.Trim('/').Split('/');
			XElement node = notebookSections;

			foreach (var part in parts)
			{
				node = node
					.Elements()
					.FirstOrDefault(e =>
						(e.Name.LocalName == "Section" || e.Name.LocalName == "SectionGroup") &&
						string.Equals(
							e.Attribute("name")?.Value, part,
							StringComparison.InvariantCultureIgnoreCase));

				if (node == null)
					return null;
			}

			return node?.Attribute("ID")?.Value;
		}


		/// <summary>
		/// Gest the current section and its child page hierarchy
		/// </summary>
		/// <returns>A Section element with Page children</returns>
		public async Task<XElement> GetSection()
		{
			return await GetSection(CurrentSectionId);
		}


		/// <summary>
		/// Gest the specified section and its child page hierarchy
		/// </summary>
		/// <returns>A Section element with Page children</returns>
		public async Task<XElement> GetSection(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}

			try
			{
				string xml = null;
				await InvokeWithRetry(() =>
				{
					onenote.GetHierarchy(id, HierarchyScope.hsPages, out xml, XMLSchema.xs2013);
				});

				if (!string.IsNullOrEmpty(xml))
				{
					return XElement.Parse(xml);
				}
			}
			catch (Exception exc) when (exc is not ThreadAbortException)
			{
				if (FallThrough)
				{
					throw;
				}

				logger.WriteLine($"error getting section {id}", exc);
			}

			return null;
		}


		/// <summary>
		/// Gets the name, file path, and OneNote hyperlink to the current section;
		/// used to build up Favorites
		/// </summary>
		/// <returns></returns>
		public async Task<HierarchyInfo> GetSectionInfo(string sectionID = null)
		{
			var secID = sectionID ?? CurrentSectionId;
			var section = await GetSection(secID);
			if (section == null)
			{
				return null;
			}

			var info = new HierarchyInfo
			{
				SectionId = secID,
				Name = section.Attribute("name")?.Value,
				Color = section.Attribute("color")?.Value
			};

			// path
			var builder = new StringBuilder();
			builder.Append($"/{info.Name}");

			var id = info.NotebookId = GetParent(secID);
			while (!string.IsNullOrEmpty(id))
			{
				onenote.GetHierarchy(id, HierarchyScope.hsSelf, out var xml, XMLSchema.xs2013);
				var x = XElement.Parse(xml);
				var n = x.Attribute("name")?.Value;

				if (n != null)
					builder.Insert(0, $"/{n}");

				if (x.Name.LocalName == "SectionGroup" && n != null)
				{
					info.SectionGroups.Insert(0, n);
				}

				id = GetParent(id);
			}

			info.Path = builder.ToString();

			var sectionId = section.Attribute("ID")?.Value;
			if (sectionId != null)
			{
				info.Link = GetHyperlink(sectionId, string.Empty);
			}

			return info;
		}


		/// <summary>
		/// Gets the name and OneNote hyperlink to the current notebook; used to build up
		/// Favorites
		/// </summary>
		/// <returns></returns>
		public async Task<HierarchyInfo> GetNotebookInfo(string notebookId = null)
		{
			notebookId ??= CurrentNotebookId;

			var notebook = await GetNotebook(notebookId, Scope.Self);
			if (notebook == null)
			{
				return null;
			}

			var name = notebook.Attribute("name")?.Value;

			return new HierarchyInfo
			{
				NotebookId = notebookId,
				Name = name,
				Path = $"/{name}",
				Link = GetHyperlink(notebookId, string.Empty)
			};
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Update...

		/// <summary>
		/// Deletes the given object from the specified page
		/// </summary>
		/// <param name="pageId">The ID of the page to modify</param>
		/// <param name="objectId">The ID of the object to remove from the page</param>
		public void DeleteContent(string pageId, string objectId)
		{
			try
			{
				onenote.DeletePageContent(pageId, objectId);
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error deleting page object {objectId}", exc);
			}
		}


		/// <summary>
		/// Deletes the given object(s) from the hierarchy; used for merging
		/// </summary>
		/// <param name="element"></param>
		public void DeleteHierarchy(string objectId)
		{
			try
			{
				onenote.DeleteHierarchy(objectId);
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error deleting hierarchy object {objectId}", exc);
			}
		}


		/// <summary>
		/// Sync updates to storage
		/// </summary>
		/// <param name="id">
		/// The ID of the notebook to sync or the current notebook by default
		/// </param>
		public async Task Sync(string id = null)
		{
			await InvokeWithRetry(() =>
			{
				onenote.SyncHierarchy(id ?? CurrentNotebookId);
			});
		}


		/// <summary>
		/// Update the current page.
		/// </summary>
		/// <param name="page">A Page</param>
		/// <param name="force">Keep all Outlines to force full page update</param>
		/// <returns>True if the page content was updated successfully</returns>
		public async Task<bool> Update(Page page, bool force = false)
		{
			if (page.HasActiveMedia())
			{
				UI.MoreMessageBox.Show(Window, Resx.HasActiveMedia);
				return false;
			}

			// must optimize before we can validate schema...
			page.OptimizeForSave(force);

			// guard against OneNote's own save-time style normalization silently producing
			// invisible text on paragraphs whose local style looks redundant with their
			// QuickStyleDef; run after OptimizeForSave so only content actually being sent
			// is scanned, and unconditionally of force since the risk depends on what IS
			// being sent, not on whether OptimizeForSave pruned anything
			page.StabilizeTextColors();

			// Skip schema validation when onenote is a test mock (non-COM object).
			// ValidateSchema is only meaningful against a real OneNote COM endpoint.
			if (Marshal.IsComObject(onenote) && !ValidateSchema(page.Root))
			{
				return false;
			}

			// dateExpectedLastModified (second param to UpdatePageConent) is merely a
			// pessimistic-locking safeguard to prevent updating parts of a shared page that
			// have since been updated; but we just don't use it at all, hence DateTime.MinValue
			//var lastModTime = element.Attribute("lastModifiedTime") is XAttribute att
			//	? DateTime.Parse(att.Value).ToUniversalTime()
			//	: DateTime.MinValue;

			//logger.WriteLine(page.Root);
			var xml = page.Root.ToString(SaveOptions.DisableFormatting);

			var stopwatch = Stopwatch.StartNew();

			var result = await InvokeWithRetry(() =>
			{
				onenote.UpdatePageContent(xml, DateTime.MinValue, XMLSchema.xs2013, true);
			});

			stopwatch.Stop();
			var elapsed = stopwatch.ElapsedMilliseconds;

			updateCount++;
			updateElapsedMs += elapsed;
			updateBytes += xml.Length;

			if (elapsed > updateMaxMs)
			{
				updateMaxMs = elapsed;
				updateMaxBytes = xml.Length;
			}

			return result;
		}


		public static bool ValidateSchema(XElement root, List<string> errors = null)
		{
			var document = new XDocument(root);

			var valid = true;
			document.Validate(schemaSet.Value, (o, e) =>
			{
				Logger.Current.WriteLine($"schema error [{o}] ({o.GetType().FullName})");
				Logger.Current.WriteLine(e.Exception);

				if (o is XAttribute attribute &&
					e.Exception.InnerException?.HResult == MinMaxInclusiveHResult)
				{
					// MinInclusive, remove negative
					if (attribute.Value.Length > 0 && attribute.Value[0] == '-' && e.Exception.InnerException.Message.Contains("MinInclusive"))
					{
						var fix = attribute.Value.Substring(1);
						Logger.Current.WriteLine($"schema error, correcting [{o}] -> adjusted [{fix}]");
						attribute.Value = fix;
						return;
					}

					// MaxInclusive, remove sci-notation
					var exp = attribute.Value.IndexOf('E');
					if (exp > 0)
					{
						var dot = attribute.Value.IndexOf('.');
						if (dot < exp - 1)
						{
							var fix = attribute.Value.Substring(0, dot + 2);
							Logger.Current.WriteLine($"schema error, correcting [{o}] -> adjusted [{fix}]");
							attribute.Value = fix;
							return;
						}
					}
				}

				Logger.Current.WriteLine("schema error, unrecognized");
				errors?.Add(e.Exception?.FormatDetails() ?? "Unrecognized schema validation error");
				valid = false;
			}
			// uncomment this parameter to collect schema validation info for GetSchemaInfo()
			// Note that validation info is not available until after Validate() returns so
			// would need to collect suspect nodes in a List<> and then attempt to correct
			// outside of the Validate callback...
			//, true
			);

			return valid;
		}


		private static XmlSchemaSet BuildSchemaSet()
		{
			var schemas = new XmlSchemaSet();
			using (var reader = new StringReader(Resx._0336_OneNoteApplication_2013))
			using (var xmlReader = XmlReader.Create(reader))
			{
				schemas.Add(SchemaNamespace, xmlReader);
			}

			schemas.Compile();
			return schemas;
		}


		/// <summary>
		/// Update the hierarchy info with the given XML; used for sorting
		/// </summary>
		/// <param name="element"></param>
		public void UpdateHierarchy(XElement element)
		{
			string xml = element.ToString(SaveOptions.DisableFormatting);

			try
			{
				onenote.UpdateHierarchy(xml);
			}
			catch (Exception exc)
			{
				logger.WriteLine("error updating hierarchy", exc);
				logger.WriteLine(element);
				logger.WriteLine();
			}
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// QuickFiling...

		/// <summary>
		/// A callback delegate for consumers who want to know the selected item in the
		/// QuickFiling dialog.
		/// </summary>
		/// <param name="nodeId"></param>
		public delegate Task SelectLocationCallback(string nodeId);


		/// <summary>
		/// Presents the QuickFiling dialog to the user and invokes the given callback
		/// when completed.
		/// </summary>
		/// <param name="title"></param>
		/// <param name="description"></param>
		/// <param name="scope"></param>
		/// <param name="callback"></param>
		public void SelectLocation(
			string title, string description, Scope scope, SelectLocationCallback callback,
			bool leaf = false)
		{
			var dialog = onenote.QuickFiling();
			try
			{
				dialog.Title = title;
				dialog.Description = description;

				// release intermediate Windows/Window RCWs immediately rather than waiting for GC
				var windows = onenote.Windows;
				try
				{
					var window = windows.CurrentWindow;
					try { dialog.ParentWindowHandle = window.WindowHandle; }
					finally
					{
						if (window is not null && Marshal.IsComObject(window))
							Marshal.ReleaseComObject(window);
					}
				}
				finally
				{
					if (Marshal.IsComObject(windows))
						Marshal.ReleaseComObject(windows);
				}

				var restriction = HierarchyElement.heNotebooks;

				switch (scope)
				{
					case Scope.Notebooks:
						dialog.TreeDepth = HierarchyElement.heNotebooks;
						break;
					case Scope.SectionGroups:
						dialog.TreeDepth = HierarchyElement.heSectionGroups;
						//dialog.TreeCollapsedState = TreeCollapsedStateType.tcsExpanded;
						dialog.ShowCreateNewNotebook();
						restriction = HierarchyElement.heSectionGroups | HierarchyElement.heNotebooks;
						break;
					case Scope.Sections:
						dialog.TreeDepth = HierarchyElement.heSections;
						restriction = HierarchyElement.heSections;
						break;
					case Scope.Containers:
						dialog.TreeDepth = HierarchyElement.heSections;
						restriction = HierarchyElement.heNotebooks |
							HierarchyElement.heSectionGroups | HierarchyElement.heSections;
						break;
					case Scope.Pages:
						dialog.TreeDepth = HierarchyElement.hePages;
						restriction = leaf
							? HierarchyElement.hePages
							: HierarchyElement.heSectionGroups | HierarchyElement.heNotebooks |
							  HierarchyElement.heSections | HierarchyElement.hePages;
						break;
				}

				dialog.AddButton(Resx.word_OK, restriction, restriction, false);

				// the dialog RCW must survive Run() since the user interacts with it asynchronously;
				// FilingCallback releases it when OnDialogClosed fires
				dialog.Run(new FilingCallback(callback, dialog));
				dialog = null;
			}
			finally
			{
				// only fires if we threw before handing the dialog to Run()
				if (dialog is not null) Marshal.ReleaseComObject(dialog);
			}
		}


		private sealed class FilingCallback : IQuickFilingDialogCallback
		{
			private readonly SelectLocationCallback userCallback;
			private IQuickFilingDialog ownedDialog;

			public FilingCallback(SelectLocationCallback usercb, IQuickFilingDialog dialog)
			{
				userCallback = usercb;
				ownedDialog = dialog;
			}

			public void OnDialogClosed(IQuickFilingDialog dialog)
			{
				try
				{
					userCallback(dialog.SelectedItem);
				}
				catch (Exception exc)
				{
					Logger.Current.WriteLine("error returned from FilingCallback", exc);
				}
				finally
				{
					if (ownedDialog is not null)
					{
						try { Marshal.ReleaseComObject(ownedDialog); }
						catch (Exception exc) { Logger.Current.WriteLine("error releasing filing dialog", exc); }
						ownedDialog = null;
					}
				}
			}
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Utilities...

		/// <summary>
		/// Exports the specified page to a file using the given format
		/// </summary>
		/// <param name="hierarchyId">The page, section, or notebook ID</param>
		/// <param name="path">The output file path</param>
		/// <param name="format">The format</param>
		public bool Export(string hierarchyId, string path, ExportFormat format)
		{
			try
			{
				onenote.Publish(hierarchyId, path, (PublishFormat)format);
				return true;
			}
			catch (Exception exc)
			{
				logger.WriteLine($"cannot publish {hierarchyId}", exc);
				return false;
			}
		}


		/// <summary>
		/// Imports the specified file under the given section, or the current section
		/// if none is specified.
		/// </summary>
		/// <param name="path">The path to a .one file</param>
		/// <param name="targetSectionId">
		/// The section to merge the file into; defaults to CurrentSectionId if not specified
		/// </param>
		/// <returns>The ID of the new hierarchy object (pageId)</returns>
		public async Task<string> Import(string path, string targetSectionId = null)
		{
			targetSectionId ??= CurrentSectionId;

			var start = await GetSection(targetSectionId);

			// Opening a .one file places its content in the transient OpenSections area
			// with its own notebook structure; need to dive down to find the page...
			//
			// OpenHierarchy, followed by SyncHierarchy should load the .one file and then
			// GetSection would load the hierarchy down to the page level. But the one:Section
			// has an attribute areAllPagesAvailable=false which means the page isn't loaded...
			// Instead use MergeSections to force loading the pages and merge into current section

			string openSectionId = null;

			await InvokeWithRetry(() =>
			{
				onenote.OpenHierarchy(path, null, out openSectionId, CreateFileType.cftSection);
			});

			if (string.IsNullOrEmpty(openSectionId))
			{
				return null;
			}

			await InvokeWithRetry(() =>
			{
				onenote.MergeSections(openSectionId, targetSectionId);
			});

			var section = await GetSection(targetSectionId);
			var ns = GetNamespace(section);

			// determine newly added pageId by comparing new section against what we started with
			var pageId = section.Descendants(ns + "Page")
				.Select(e => e.Attribute("ID").Value)
				.Except(start.Descendants(ns + "Page").Select(e => e.Attribute("ID").Value))
				.FirstOrDefault();

			return pageId;
		}


		/// <summary>
		/// Forces OneNote to jump to the specified object, onenote Uri, or Web Uri
		/// </summary>
		/// <param name="uri">A pageId, sectionId, notebookId, onenote:URL, or Web URL</param>
		public async Task<bool> NavigateTo(string uri, bool newWindow = false)
		{
			if (uri.StartsWith("onenote:") || uri.StartsWith("http"))
			{
				return await InvokeWithRetry(() =>
				{
					onenote.NavigateToUrl(uri, newWindow);
				});
			}
			else
			{
				// must be an ID
				return await NavigateTo(uri, string.Empty);
			}
		}


		/// <summary>
		/// Forces OneNote to jump to a specific object on a given page.
		/// </summary>
		/// <param name="pageId">The page ID</param>
		/// <param name="objectId">The object ID</param>
		/// <returns></returns>
		public async Task<bool> NavigateTo(string pageId, string objectId)
		{
			return await InvokeWithRetry(() =>
			{
				onenote.NavigateTo(pageId, objectId);
			});
		}


		/// <summary>
		/// Open a notebook folder, section group folder, or section .one file
		/// </summary>
		/// <param name="path">The physical path of the data to open.</param>
		/// <returns>The ID of the notebook, section group, or section that was opened.</returns>
		public async Task<string> OpenHierarchy(string path)
		{
			string objectID = null;
			await InvokeWithRetry(() =>
			{
				onenote.OpenHierarchy(path, null, out objectID, CreateFileType.cftNotebook);
			});

			return objectID;
		}


		/// <summary>
		/// Search pages under the specified hierarchy node using the given query.
		/// </summary>
		/// <param name="nodeId">
		/// Can be String.Empty for all notebooks, CurrentNotebookId, CurrentSectionId,
		/// or CurrentPageId
		/// </param>
		/// <param name="query">The search string</param>
		/// <param name="unindexed">True to include unindexed pages in query</param>
		/// <returns>An hierarchy of pages whose content matches the search string</returns>
		public XElement Search(string nodeId, string query, bool unindexed = false)
		{
			// Windows Search doesn't handle symbols well
			query = Regex.Replace(query, @"[\p{P}<>$^=+]", String.Empty).Trim();

			if (query.IsNullOrEmpty())
			{
				logger.WriteLine("search string is empty after filtering symbols");
				return new XElement("empty");
			}

			try
			{
				onenote.FindPages(nodeId, query, out var xml, unindexed, false, XMLSchema.xs2013);

				var results = XElement.Parse(xml);

				// remove recyclebin nodes
				results.Descendants()
					.Where(n => n.Name.LocalName == "UnfiledNotes" ||
								n.Attribute("isRecycleBin") != null ||
								n.Attribute("isInRecycleBin") != null)
					.Remove();

				return results;
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error searching for /{query}/", exc);
				return new XElement("empty");
			}
		}


		/// <summary>
		/// Search the hierarchy node for the specified meta tag
		/// </summary>
		/// <param name="nodeId">The root node: notebook, section, or page</param>
		/// <param name="name">The search string, meta key name</param>
		/// <param name="includeRecycleBin">True to include recycle bin section groups</param>
		/// <returns>A hierarchy XML starting at the given node.</returns>
		public async Task<XElement> SearchMeta(
			string nodeId, string name, bool includeRecycleBin = false)
		{
			string xml = null;

			/*
			 * FindMeta is hardly 100% accurate. It's also not much more efficient than getting
			 * the hierarchy and then filtering on meta elements. So let's do that instead!
			 * 
			await InvokeWithRetry(() =>
			{
				onenote.FindMeta(nodeId, name, out xml, true, XMLSchema.xs2013);
			});
			 */

			await InvokeWithRetry(() =>
			{
				onenote.GetHierarchy(nodeId, HierarchyScope.hsPages, out xml, XMLSchema.xs2013);
			});

			if (string.IsNullOrWhiteSpace(xml))
			{
				// only case was immediately after an Office upgrade but...
				return null;
			}

			XElement hierarchy;
			try
			{
				hierarchy = XElement.Parse(xml);
			}
			catch (Exception exc)
			{
				// possible problem with older schema of serialized Reminder
				logger.WriteLine("error parsing hierarchy XML in SearchMeta()", exc);
				logger.WriteLine($"XML to parse is [{xml}]");
				return null;
			}

			var ns = hierarchy.GetNamespaceOfPrefix(Prefix);

			// prune tree, leaving only pages with named meta element

			hierarchy.Descendants(ns + "Page")
				.Where(e => !e.Elements(ns + "Meta").Attributes("name").Any(a => a.Value == name))
				.Remove();

			hierarchy.Descendants(ns + "Section")
				.Where(e => !e.HasElements)
				.Remove();

			hierarchy.Descendants(ns + "SectionGroup")
				.Where(e => !e.Descendants(ns + "Page").Any() ||
					// ignore recycle bins
					(!includeRecycleBin && e.Attributes("isRecycleBin").Any())
					)
				.Remove();

			hierarchy.Elements(ns + "Notebook")
				.Where(e => !e.HasElements)
				.Remove();

			return hierarchy;
		}


		/// <summary>
		/// Special helper for DiagnosticsCommand; returns a JSON array of all open OneNote
		/// windows. The current window is identified by IsCurrent=true and carries additional
		/// properties (notebook/page/section IDs, docked location, etc.).
		/// </summary>
		public async Task<string> CollectWindowDiagnostics()
		{
			var windows = await GetWindows();
			return JsonConvert.SerializeObject(windows, Newtonsoft.Json.Formatting.Indented);
		}
	}
}
