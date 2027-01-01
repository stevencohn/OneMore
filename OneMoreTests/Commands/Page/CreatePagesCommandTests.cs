//************************************************************************************************
// Copyright © 2027 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Commands.Page
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.Commands;
	using System.Threading.Tasks;

	/*
	 * Test Protocol - CreatePagesCommand
	 * Create pages in the current section from a list, table column, spreadsheet, or image.
	 *
	 *   1. Invoke Create Pages in an empty section
	 *   2. Confirm that nothing happens
	 */

	[TestClass]
	public class CreatePagesCommandTests : TestBase
	{
		private const string PageId = "page-1";


		[TestMethod]
		public async Task CreatePages_NoCurrentPage_DoesNothing()
		{
			// Arrange: no current page, as in an empty section
			Mock.CurrentPageId = string.Empty;
			var cmd = new CreatePagesCommand();
			cmd.SetLogger(Logger.Current);

			// Act
			await cmd.Execute();

			// Assert
			Assert.IsNull(GetUpdatedPage(PageId), "UpdatePageContent should not be called");
		}
	}
}
