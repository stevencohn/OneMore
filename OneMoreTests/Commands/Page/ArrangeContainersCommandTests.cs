//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Commands.Page
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.Commands;
	using System.Xml.Linq;

	/*
	 * Test Protocol - ArrangeContainersCommand
	 * Arranges containers (outlines) on a page; must not fail on malformed outlines
	 *
	 * 	1. More/Page/Arrange Containers on a page with multiple containers
	 * 	2. Confirm the containers are arranged and no error is reported
	 */

	[TestClass]
	public class ArrangeContainersCommandTests : TestBase
	{
		private static readonly XNamespace Ns =
			"http://schemas.microsoft.com/office/onenote/2013/onenote";


		[TestMethod]
		public void HasGeometryRequiresPositionAndSize()
		{
			var full = new XElement(Ns + "Outline",
				new XElement(Ns + "Position", new XAttribute("x", "1"), new XAttribute("y", "2")),
				new XElement(Ns + "Size", new XAttribute("width", "3"), new XAttribute("height", "4")));

			var noSize = new XElement(Ns + "Outline",
				new XElement(Ns + "Position", new XAttribute("x", "1"), new XAttribute("y", "2")));

			var noPosition = new XElement(Ns + "Outline",
				new XElement(Ns + "Size", new XAttribute("width", "3"), new XAttribute("height", "4")));

			Assert.IsTrue(ArrangeContainersCommand.HasGeometry(full, Ns));
			Assert.IsFalse(ArrangeContainersCommand.HasGeometry(noSize, Ns));
			Assert.IsFalse(ArrangeContainersCommand.HasGeometry(noPosition, Ns));
		}


		// ERR-231: ResizeContainerToPresetWidth must skip selected outlines without Size
		[TestMethod]
		public void SelectContainersSkipsOutlinesWithoutSize()
		{
			var withSize = new XElement(Ns + "Outline",
				new XAttribute("selected", "all"),
				new XElement(Ns + "Size", new XAttribute("width", "3"), new XAttribute("height", "4")));

			var noSize = new XElement(Ns + "Outline",
				new XAttribute("selected", "partial"),
				new XElement(Ns + "Position", new XAttribute("x", "1"), new XAttribute("y", "2")));

			var unselected = new XElement(Ns + "Outline",
				new XElement(Ns + "Size", new XAttribute("width", "3"), new XAttribute("height", "4")));

			var result = ResizeContainerToPresetWidthCommand.SelectContainers(
				new[] { withSize, noSize, unselected }, Ns);

			Assert.AreEqual(1, result.Count);
			Assert.AreSame(withSize, result[0]);
		}
	}
}
