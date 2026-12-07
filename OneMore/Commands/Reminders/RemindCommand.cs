//************************************************************************************************
// Copyright © 2021 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using River.OneMoreAddIn.Models;
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Text.RegularExpressions;
	using System.Threading.Tasks;
	using System.Windows.Forms;
	using System.Xml.Linq;
	using Resx = Properties.Resources;


	/// <summary>
	/// Creates or updates a reminder for the current paragraph. The cursor must be positioned
	/// on the paragraph of interest with no text range selected. You can select one tag to
	/// associate with the reminder; it is recommended that you select a checkable tag, but
	/// any tag will do.
	/// </summary>
	[CommandService]
	internal class RemindCommand : Command
	{
		private Page page;
		private XNamespace ns;


		public RemindCommand()
		{
		}


		public override async Task Execute(params object[] args)
		{
			if (args.Length > 0 && args[0] is string arg)
			{
				// received via toast activation
				await NavigateToReminder(arg);
				return;
			}

			await using var one = new OneNote(out page, out ns);
			PageNamespace.Set(ns);

			if (!await ConfirmSingleWindow(one, page.PageId))
			{
				return;
			}

			var paragraph = page.Root.Descendants(ns + "T")
				.Where(e => e.Attribute("selected")?.Value == "all")
				.Select(e => e.Parent)
				.FirstOrDefault();

			if (paragraph == null)
			{
				ShowError(Resx.RemindCommand_noContext);
				return;
			}

			var reminder = await GetReminder(one, paragraph);

			using var dialog = new RemindDialog(reminder, false);
			if (dialog.ShowDialog(owner) == DialogResult.OK)
			{
				if (SetReminder(paragraph, dialog.Reminder))
				{
					await one.Update(page);
				}
			}
		}


		private async Task NavigateToReminder(string args)
		{
			var parts = args.Split(';');
			var pageId = parts[0];
			var objectId = parts[1];

			await using var one = new OneNote();
			Native.SetForegroundWindow(one.WindowHandle);
			await one.NavigateTo(pageId, objectId);

			page = await one.GetPage(pageId);
			ns = page.Namespace;

			var paragraph = FindParagraph(one, objectId);
			if (paragraph is null)
			{
				logger.WriteLine($"reminder paragraph {objectId} not found on page {pageId}");
				ShowError(Resx.RemindCommand_noReminder);
				return;
			}

			var reminder = await GetReminder(one, paragraph);
			if (reminder is null)
			{
				ShowError(Resx.RemindCommand_noReminder);
				return;
			}

			using var dialog = new RemindDialog(reminder, true);
			if (dialog.ShowDialog(owner) == DialogResult.OK)
			{
				if (SetReminder(paragraph, dialog.Reminder))
				{
					await one.Update(page);
				}
			}

			if (reminder.Silent || reminder.Snooze != SnoozeRange.None)
			{
				RemindScheduler.CancelOverride(reminder);
			}
			else
			{
				var started = (
					reminder.Status == ReminderStatus.InProgress ||
					reminder.Status == ReminderStatus.Waiting) &&
					DateTime.UtcNow.CompareTo(reminder.Started) > 0;

				RemindScheduler.ScheduleNotification(reminder, started);
			}
		}


		private XElement FindParagraph(OneNote one, string objectId)
		{
			var paragraph = page.Root.Descendants(ns + "OE")
				.FirstOrDefault(e => e.Attribute("objectID")?.Value == objectId);

			if (paragraph is not null)
			{
				return paragraph;
			}

			// objectID is no longer valid; fall back to the reminder's stable anchor
			var reminders = new ReminderSerializer().LoadReminders(page);
			var reminder = reminders.Find(r => r.ObjectId == objectId);
			if (reminder is null)
			{
				return null;
			}

			return new ReminderLocator(one, page, reminders).Locate(reminder);
		}


		private async Task<Reminder> GetReminder(OneNote one, XElement paragraph)
		{
			var objectID = paragraph.Attribute("objectID")?.Value;
			if (string.IsNullOrEmpty(objectID))
			{
				return null;
			}

			var reminders = new ReminderSerializer().LoadReminders(page);
			var locator = new ReminderLocator(one, page, reminders);
			var reminder = await locator.Resolve(paragraph);

			if (reminder is not null &&
				!string.IsNullOrEmpty(reminder.Symbol) && reminder.Symbol != "0")
			{
				// check tag still exists
				var index = page.GetTagDefIndex(reminder.Symbol);
				if (index is not null)
				{
					var tag = paragraph.Elements(ns + "Tag")
						.FirstOrDefault(e => e.Attribute("index").Value == index);

					if (tag is not null)
					{
						// synchronize reminder with tag
						if (tag.Attribute("completed")?.Value == "true" &&
							reminder.Status != ReminderStatus.Completed)
						{
							reminder.Status = ReminderStatus.Completed;
							reminder.Percent = 100;

							var completionDate = tag.Attribute("completionDate")?.Value;
							reminder.Completed = string.IsNullOrEmpty(completionDate)
								? DateTime.UtcNow
								: DateTime.Parse(completionDate, AddIn.Locale);
						}

						if (string.IsNullOrEmpty(reminder.ObjectUri))
						{
							// patch old reminders with objectID
							reminder.ObjectUri = one.GetHyperlink(page.PageId, objectID);
						}

						return reminder;
					}
				}
			}

			// either no meta or meta is orphaned from its tag so create a new one...

			return MakeReminder(one, locator, paragraph, objectID);
		}


		private Reminder MakeReminder(OneNote one, ReminderLocator locator, XElement paragraph, string objectID)
		{
			var text = paragraph.Value;

			// get only raw text without <span> et al. This direct pattern match feels risky but
			// it seems to work for Unicode strings like Chinese whereas XElement.Parse will fail
			text = Regex.Replace(text, "<[^>]+>", string.Empty);
			if (text.Length > 40)
			{
				text = text.Substring(0, 40) + "...";
			}

			var reminder = new Reminder(objectID)
			{
				ObjectUri = one.GetHyperlink(page.PageId, objectID),
				AnchorId = locator.CreateAnchor(paragraph),
				Subject = text
			};

			var tag = paragraph.Elements(ns + "Tag").FirstOrDefault();
			if (tag != null)
			{
				// use existing tag on paragraph, synchronize reminder with this tag
				reminder.TagIndex = tag.Attribute("index").Value;
				reminder.Symbol = page.GetTagDefSymbol(reminder.TagIndex);

				reminder.Created = DateTime.Parse(tag.Attribute("creationDate").Value, AddIn.Locale);

				var completionDate = tag.Attribute("creationDate");
				if (completionDate != null)
				{
					reminder.Completed = DateTime.Parse(completionDate.Value, AddIn.Locale);
				}
			}
			else
			{
				// use default symbol
				// if dialog is cancelled, OneNote will clean up the unused TagDef
				reminder.TagIndex = page.AddTagDef(reminder.Symbol,
					string.Format(Resx.RemindCommand_nameFormat, reminder.Due.ToFriendlyString()));
			}

			return reminder;
		}


		private bool SetReminder(XElement paragraph, Reminder reminder)
		{
			var index = page.GetTagDefIndex(reminder.Symbol);
			if (index == null)
			{
				index = page.AddTagDef(reminder.Symbol,
					string.Format(Resx.RemindCommand_nameFormat, reminder.Due.ToFriendlyString()));

				reminder.TagIndex = index;
			}

			var tag = paragraph.Elements(ns + "Tag")
				.FirstOrDefault(e => e.Attribute("index").Value == index);

			if (tag == null)
			{
				// tags must be ordered by index even within their containing paragraph
				// so take all, remove from paragraph, append, sort, re-add...

				var tags = paragraph.Elements(ns + "Tag").ToList();
				tags.ForEach(t => t.Remove());

				// synchronize tag with reminder
				var completed = reminder.Status == ReminderStatus.Completed
					? "true" : "false";

				tag = new XElement(ns + "Tag",
					new XAttribute("index", index),
					new XAttribute("completed", completed),
					new XAttribute("disabled", "false")
					);

				tags.Add(tag);

				paragraph.AddFirst(tags.OrderBy(t => t.Attribute("index").Value));
			}
			else
			{
				// synchronize tag with reminder
				var tcompleted = tag.Attribute("completed").Value == "true";
				var rcompleted = reminder.Status == ReminderStatus.Completed;
				if (tcompleted != rcompleted)
				{
					tag.Attribute("completed").Value = rcompleted ? "true" : "false";
				}
			}

			new ReminderSerializer().StoreReminder(page, reminder);

			return true;
		}


		internal static async Task ReportDiagnostics(ILogger logger)
		{
			await using var one = new OneNote(out var spage, out var sns);

			if (spage is null)
			{
				return;
			}

			logger.WriteLine();
			logger.WriteLine($"Reminders on current page ({spage.Title})");
			var reminders = new ReminderSerializer().LoadReminders(spage);

			if (!reminders.Any())
			{
				return;
			}

			var map = new List<string>();
			spage.Root.Descendants(sns + "OE").ForEach(e =>
			{
				map.Add(one.GetHyperlink(spage.PageId, e.Attribute("objectID").Value));
			});

			foreach (var reminder in reminders)
			{
				var subject = reminder.Subject;
				if (subject.Length > 40) subject = subject.Substring(0, 38);
				var start = reminder.Start.ToLocalTime().ToString();
				var due = reminder.Due.ToLocalTime().ToString();

				var status = string.Empty;
				if (!spage.Root.Descendants(sns + "OE").Any(e =>
					e.Attribute("objectID").Value == reminder.ObjectId))
				{
					if (string.IsNullOrEmpty(reminder.ObjectUri) ||
						!map.Contains(reminder.ObjectUri))
					{
						status = $"(orphaned)";
					}
				}

				logger.WriteLine($"- start:{start,22} due:{due,22} \"{subject}\" {status}");
			}
		}
	}
}
