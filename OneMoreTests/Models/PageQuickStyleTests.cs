//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Models
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using System.Linq;
	using System.Xml.Linq;
	using OnePage = River.OneMoreAddIn.Models.Page;


	/*
	 * Test Protocol
	 * Models/Page quick style merging
	 *
	 *   MergeQuickStyles — returns a mapping from each source quick style index to the
	 *     index of the corresponding style on the target page
	 *   ApplyStyleMapping — rewrites quickStyleIndex references using those mappings
	 */

	[TestClass]
	public class PageQuickStyleTests : TestBase
	{
		private static readonly XNamespace Ns =
			"http://schemas.microsoft.com/office/onenote/2013/onenote";


		[TestMethod]
		public void MergeQuickStyles_IdenticalStyleAtOtherIndex_IsRemapped()
		{
			var target = MakePage(Def(0, "p"), Def(1, "h2"));
			var source = MakePage(Def(0, "h2"), Def(1, "p"));
			var content = MakeContent(0, 1);

			target.ApplyStyleMapping(target.MergeQuickStyles(source), content);

			CollectionAssert.AreEqual(new[] { "1", "0" }, Indices(content));
			Assert.AreEqual(2, Defs(target));
		}


		[TestMethod]
		public void MergeQuickStyles_DifferingHeading_IsAppendedByDefault()
		{
			var target = MakePage(Def(0, "p"), Def(1, "h2", "#FF0000"));
			var source = MakePage(Def(0, "p"), Def(1, "h2", "#0000FF"));
			var content = MakeContent(1);

			target.ApplyStyleMapping(target.MergeQuickStyles(source), content);

			CollectionAssert.AreEqual(new[] { "2" }, Indices(content));
			Assert.AreEqual(3, Defs(target));
			Assert.IsNull(content.Elements().First().Attribute("style"));
		}


		[TestMethod]
		public void MergeQuickStyles_InlineHeadings_UsesTargetHeadingWithSourceLook()
		{
			var target = MakePage(Def(0, "p"), Def(1, "h2", "#FF0000"));
			var source = MakePage(Def(0, "h2", "#0000FF"), Def(1, "p"));
			var content = MakeContent(0);

			var map = target.MergeQuickStyles(source, inlineHeadings: true);
			target.ApplyStyleMapping(map, content);

			CollectionAssert.AreEqual(new[] { "1" }, Indices(content));
			Assert.AreEqual(2, Defs(target));

			var css = content.Elements().First().Attribute("style").Value;
			StringAssert.Contains(css, "color:#0000FF");
			StringAssert.Contains(css, "font-weight:normal");
		}


		[TestMethod]
		public void ApplyStyleMapping_InlineHeading_KeepsExistingFormatting()
		{
			var target = MakePage(Def(0, "h2", "#FF0000"));
			var source = MakePage(Def(0, "h2", "#0000FF"));
			var content = MakeContent(0);
			content.Elements().First().SetAttributeValue("style", "color:#00FF00");

			var map = target.MergeQuickStyles(source, inlineHeadings: true);
			target.ApplyStyleMapping(map, content);

			var css = content.Elements().First().Attribute("style").Value;
			StringAssert.Contains(css, "color:#00FF00");
			Assert.IsFalse(css.Contains("#0000FF"));
		}


		[TestMethod]
		public void ApplyStyleMapping_OverlappingIndices_DoNotChain()
		{
			var target = MakePage(Def(0, "p"), Def(1, "h1"), Def(2, "h2"));
			var source = MakePage(Def(0, "h2"), Def(1, "p"), Def(2, "h1"));
			var content = MakeContent(0, 1, 2);

			target.ApplyStyleMapping(target.MergeQuickStyles(source), content);

			CollectionAssert.AreEqual(new[] { "2", "0", "1" }, Indices(content));
		}


		[TestMethod]
		public void MergeQuickStyles_MissingStyle_IsAppended()
		{
			var target = MakePage(Def(0, "p"));
			var source = MakePage(Def(0, "h2"));
			var content = MakeContent(0);

			var map = target.MergeQuickStyles(source, inlineHeadings: true);
			target.ApplyStyleMapping(map, content);

			CollectionAssert.AreEqual(new[] { "1" }, Indices(content));
			Assert.AreEqual(2, Defs(target));
		}


		// ========================================================================================
		// Helpers

		private static XElement Def(int index, string name, string color = "automatic")
		{
			return new XElement(Ns + "QuickStyleDef",
				new XAttribute("index", index),
				new XAttribute("name", name),
				new XAttribute("font", "Calibri"),
				new XAttribute("fontSize", "11.0"),
				new XAttribute("fontColor", color),
				new XAttribute("highlightColor", "automatic"),
				new XAttribute("spaceBefore", "0.0"),
				new XAttribute("spaceAfter", "0.0"));
		}


		private static int Defs(OnePage page) => page.Root.Elements(Ns + "QuickStyleDef").Count();


		private static string[] Indices(XElement content) => content
			.Elements(Ns + "OE")
			.Select(e => e.Attribute("quickStyleIndex").Value)
			.ToArray();


		private static XElement MakeContent(params int[] indices)
		{
			return new XElement(Ns + "OEChildren",
				indices.Select(i => new XElement(Ns + "OE",
					new XAttribute("quickStyleIndex", i))));
		}


		private static OnePage MakePage(params XElement[] defs)
		{
			return new OnePage(new XElement(Ns + "Page",
				new XAttribute(XNamespace.Xmlns + "one", Ns.NamespaceName),
				defs));
		}
	}
}
