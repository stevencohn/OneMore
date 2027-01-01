//************************************************************************************************
// Copyright © 2027 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Commands.Snippets
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.Commands;
	using System.Threading.Tasks;
	using System.Xml.Linq;

	/*
	 * Test Protocol - Insert commands with no current page
	 * The Insert commands require a page; with none, they must return quietly rather than
	 * throw a NullReferenceException (GitHub issue #3017, telemetry ERR-269).
	 *
	 *   1. Open an empty section so there is no current page
	 *   2. Invoke each of Insert Calendar, Text Box, Expand/Collapse, Line, Status and Emoji
	 *   3. Confirm that nothing happens
	 */

	[TestClass]
	public class InsertNoCurrentPageTests : TestBase
	{
		private const string PageId = "page-1";


		[TestMethod]
		public async Task InsertCalendar_NoCurrentPage_DoesNothing()
		{
			await AssertDoesNothing(new InsertCalendarCommand());
		}


		[TestMethod]
		public async Task InsertEmoji_NoCurrentPage_DoesNothing()
		{
			// replaying a symbol bypasses the emoji picker dialog
			await AssertDoesNothing(new InsertEmojiCommand(), new XElement("symbols", "x"));
		}


		[TestMethod]
		public async Task InsertExpand_NoCurrentPage_DoesNothing()
		{
			await AssertDoesNothing(new InsertExpandCommand());
		}


		[TestMethod]
		public async Task InsertLine_NoCurrentPage_DoesNothing()
		{
			await AssertDoesNothing(new InsertSingleLineCommand());
		}


		[TestMethod]
		public async Task InsertStatus_NoCurrentPage_DoesNothing()
		{
			await AssertDoesNothing(new InsertBlueStatusCommand());
		}


		[TestMethod]
		public async Task InsertTextBox_NoCurrentPage_DoesNothing()
		{
			await AssertDoesNothing(new InsertTextBoxCommand());
		}


		private async Task AssertDoesNothing(Command command, params object[] args)
		{
			// Arrange: no current page, as in an empty section
			Mock.CurrentPageId = string.Empty;
			command.SetLogger(Logger.Current);

			// Act
			await command.Execute(args);

			// Assert
			Assert.IsNull(GetUpdatedPage(PageId), "UpdatePageContent should not be called");
		}
	}
}
