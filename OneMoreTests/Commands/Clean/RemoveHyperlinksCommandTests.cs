//************************************************************************************************
// Copyright © 2027 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Commands.Clean
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.Commands;
	using River.OneMoreAddIn.Tests.Builders;
	using System.Linq;
	using System.Threading.Tasks;
	using System.Xml.Linq;

	/*
	 * Test Protocol - RemoveHyperlinksCommand
	 * Remove hyperlinks from the selected text, or the entire page if nothing is selected,
	 * keeping the link text.
	 *
	 *   1. Invoke Clean/Remove Hyperlinks on a page containing links
	 *   2. Confirm that the links are removed and their text is preserved
	 *   3. Invoke it in an empty section and confirm that nothing happens
	 */

	[TestClass]
	public class RemoveHyperlinksCommandTests : TestBase
	{
		private const string PageId = "page-1";
		private static readonly XNamespace Ns =
			"http://schemas.microsoft.com/office/onenote/2013/onenote";


		private static Task ExecuteCommand()
		{
			var cmd = new RemoveHyperlinksCommand();
			cmd.SetLogger(Logger.Current);
			return cmd.Execute();
		}


		[TestMethod]
		public async Task RemoveHyperlinks_NoCurrentPage_DoesNothing()
		{
			// Arrange: no current page, as in an empty section
			Mock.CurrentPageId = string.Empty;

			// Act
			await ExecuteCommand();

			// Assert
			Assert.IsNull(GetUpdatedPage(PageId), "UpdatePageContent should not be called");
		}


		[TestMethod]
		public async Task RemoveHyperlinks_LinkedText_KeepsTextOnly()
		{
			// Arrange
			var oe = new XElement(Ns + "OE",
				new XElement(Ns + "T",
					new XCData("see <a href=\"https://example.com\">the docs</a> here")));

			var xml = new PageBuilder(PageId, "Remove Hyperlinks Test")
				.WithElement(oe)
				.Build();

			SetupPage(PageId, xml);

			// Act
			await ExecuteCommand();

			// Assert
			var updated = GetUpdatedPage(PageId);
			var text = updated
				.Descendants(Ns + "T")
				.Select(t => t.Value)
				.FirstOrDefault(v => v.Contains("the docs"));

			Assert.AreEqual("see the docs here", text);
		}
	}
}
