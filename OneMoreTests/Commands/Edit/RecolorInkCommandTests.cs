//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Commands.Edit
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.Commands;
	using River.OneMoreAddIn.Models;
	using River.OneMoreAddIn.Tests.Builders;
	using System;
	using System.Drawing;
	using System.IO;
	using System.Linq;
	using System.Windows.Ink;
	using System.Windows.Input;
	using System.Xml.Linq;
	using MediaColor = System.Windows.Media.Color;


	[TestClass]
	public class RecolorInkCommandTests
	{
		private const string PageId = "page-1";
		private const double QuarterMmDip = 25.0 * 96 / 2540;
		private static readonly XNamespace Ns =
			"http://schemas.microsoft.com/office/onenote/2013/onenote";


		[TestMethod]
		public void Recolor_AlreadyThinnedQuarterMmStroke_RestoresExplicitSizeTags()
		{
			// Arrange: save a 0.25mm stroke without KeepDefaultPenSize so WPF omits
			// TAG_PEN_WIDTH (0x45) and TAG_PEN_HEIGHT (0x46)
			var black = MediaColor.FromArgb(0xFF, 0x00, 0x00, 0x00);
			var raw = MakeIsfBytes(MakeStroke(black, QuarterMmDip, QuarterMmDip));
			Assert.IsFalse(ContainsTagBytePair(raw, 0x45, 0x19));
			Assert.IsFalse(ContainsTagBytePair(raw, 0x46, 0x19));

			var page = BuildInkPage(Convert.ToBase64String(raw));

			// Act
			var count = RecolorInkCommand.Recolor(page, black, Color.FromArgb(0xFF, 0xB0, 0x00));

			// Assert
			Assert.AreEqual(1, count);
			var updatedBytes = ReadInkBytes(page);
			Assert.IsTrue(ContainsTagBytePair(updatedBytes, 0x45, 0x19),
				"Expected explicit TAG_PEN_WIDTH (25 HIMETRIC) in ISF");
			Assert.IsTrue(ContainsTagBytePair(updatedBytes, 0x46, 0x19),
				"Expected explicit TAG_PEN_HEIGHT (25 HIMETRIC) in ISF");

			var stroke = ReadStrokes(updatedBytes)[0];
			Assert.AreEqual(MediaColor.FromArgb(0xFF, 0xFF, 0xB0, 0x00),
				stroke.DrawingAttributes.Color);
			Assert.AreEqual(25, Math.Round(stroke.DrawingAttributes.Width * 2540 / 96));
			Assert.AreEqual(25, Math.Round(stroke.DrawingAttributes.Height * 2540 / 96));
		}


		[TestMethod]
		public void Recolor_HighlighterStroke_PreservesTransparency()
		{
			// Arrange: OneNote stores highlighters with alpha 0x80 (ISF TAG_TRANSPARENCY 0x50 0x7F)
			var yellow = MediaColor.FromArgb(0x80, 0xFF, 0xFC, 0x00);
			var width = 200.0 * 96 / 2540;
			var height = 400.0 * 96 / 2540;
			var raw = MakeIsfBytes(MakeStroke(yellow, width, height, isHighlighter: true));
			var page = BuildInkPage(Convert.ToBase64String(raw));

			// Act: color picker returns an opaque System.Drawing.Color (A = 255)
			var count = RecolorInkCommand.Recolor(page, yellow, Color.FromArgb(0xFF, 0x00, 0x80, 0x00));

			// Assert
			Assert.AreEqual(1, count);
			var updatedBytes = ReadInkBytes(page);
			Assert.IsTrue(ContainsTagBytePair(updatedBytes, 0x50, 0x7F),
				"Expected ISF TAG_TRANSPARENCY (0x50 0x7F) to be preserved");

			var attrs = ReadStrokes(updatedBytes)[0].DrawingAttributes;
			Assert.AreEqual(MediaColor.FromArgb(0x80, 0x00, 0x80, 0x00), attrs.Color);
			Assert.IsTrue(attrs.IsHighlighter);
			Assert.AreEqual(StylusTip.Rectangle, attrs.StylusTip);
		}


		[TestMethod]
		public void Recolor_MixedColorsAndWidths_UpdatesOnlyMatchingAndPreservesWidths()
		{
			// Arrange: 0.5mm black stroke and 1.0mm red stroke in the same InkDrawing
			var black = MediaColor.FromArgb(0xFF, 0x00, 0x00, 0x00);
			var red = MediaColor.FromArgb(0xFF, 0xE7, 0x12, 0x25);
			var halfMm = 50.0 * 96 / 2540;
			var oneMm = 100.0 * 96 / 2540;

			var raw = MakeIsfBytes(
				MakeStroke(black, halfMm, halfMm),
				MakeStroke(red, oneMm, oneMm));
			var page = BuildInkPage(Convert.ToBase64String(raw));

			// Act
			var count = RecolorInkCommand.Recolor(page, black, Color.FromArgb(0xFF, 0x00, 0x5A, 0x9E));

			// Assert
			Assert.AreEqual(1, count);
			var strokes = ReadStrokes(ReadInkBytes(page));
			Assert.AreEqual(2, strokes.Count);
			Assert.AreEqual(MediaColor.FromArgb(0xFF, 0x00, 0x5A, 0x9E),
				strokes[0].DrawingAttributes.Color);
			Assert.AreEqual(50, Math.Round(strokes[0].DrawingAttributes.Width * 2540 / 96));
			Assert.AreEqual(red, strokes[1].DrawingAttributes.Color);
			Assert.AreEqual(100, Math.Round(strokes[1].DrawingAttributes.Width * 2540 / 96));
		}


		[TestMethod]
		public void Recolor_UnmatchedQuarterMmStroke_KeepsExplicitSizeTags()
		{
			// Arrange: 0.5mm black stroke and 0.25mm red stroke in the same InkDrawing. The
			// red stroke is nudged so its size tags are written, as they are by OneNote
			var black = MediaColor.FromArgb(0xFF, 0x00, 0x00, 0x00);
			var red = MediaColor.FromArgb(0xFF, 0xE7, 0x12, 0x25);
			var halfMm = 50.0 * 96 / 2540;
			var nudged = QuarterMmDip + 0.00001;

			var raw = MakeIsfBytes(
				MakeStroke(black, halfMm, halfMm),
				MakeStroke(red, nudged, nudged));
			Assert.IsTrue(ContainsTagBytePair(raw, 0x45, 0x19));
			Assert.IsTrue(ContainsTagBytePair(raw, 0x46, 0x19));

			var page = BuildInkPage(Convert.ToBase64String(raw));

			// Act: recolor only the black stroke
			var count = RecolorInkCommand.Recolor(page, black, Color.FromArgb(0xFF, 0x00, 0x5A, 0x9E));

			// Assert: the red stroke is re-saved too and must not lose its size tags
			Assert.AreEqual(1, count);
			var updatedBytes = ReadInkBytes(page);
			Assert.IsTrue(ContainsTagBytePair(updatedBytes, 0x45, 0x19),
				"Expected explicit TAG_PEN_WIDTH (25 HIMETRIC) in ISF");
			Assert.IsTrue(ContainsTagBytePair(updatedBytes, 0x46, 0x19),
				"Expected explicit TAG_PEN_HEIGHT (25 HIMETRIC) in ISF");

			var strokes = ReadStrokes(updatedBytes);
			Assert.AreEqual(red, strokes[1].DrawingAttributes.Color);
			Assert.AreEqual(25, Math.Round(strokes[1].DrawingAttributes.Width * 2540 / 96));
			Assert.AreEqual(25, Math.Round(strokes[1].DrawingAttributes.Height * 2540 / 96));
		}


		private static Stroke MakeStroke(
			MediaColor color, double width, double height, bool isHighlighter = false)
		{
			var points = new StylusPointCollection
			{
				new StylusPoint(10, 10),
				new StylusPoint(100, 10)
			};

			var attributes = new DrawingAttributes
			{
				Color = color,
				Width = width,
				Height = height,
				IsHighlighter = isHighlighter,
				StylusTip = isHighlighter ? StylusTip.Rectangle : StylusTip.Ellipse
			};

			return new Stroke(points, attributes);
		}


		private static byte[] MakeIsfBytes(params Stroke[] strokes)
		{
			var collection = new StrokeCollection(strokes);
			using (var stream = new MemoryStream())
			{
				collection.Save(stream);
				return stream.ToArray();
			}
		}


		private static Page BuildInkPage(string base64Isf)
		{
			var drawing = new XElement(Ns + "InkDrawing",
				new XAttribute("objectID", "ink-1"),
				new XAttribute("selected", "all"),
				new XElement(Ns + "Data", base64Isf));

			var xml = new PageBuilder(PageId, "Recolor Ink Test")
				.WithElement(drawing)
				.Build();

			return new Page(XElement.Parse(xml));
		}


		private static byte[] ReadInkBytes(Page page)
		{
			var data = page.Root.Descendants(Ns + "InkDrawing")
				.First()
				.Element(Ns + "Data")
				.Value;

			return Convert.FromBase64String(data);
		}


		private static StrokeCollection ReadStrokes(byte[] bytes)
		{
			using (var stream = new MemoryStream(bytes))
			{
				return new StrokeCollection(stream);
			}
		}


		private static bool ContainsTagBytePair(byte[] bytes, byte tag, byte value)
		{
			for (var i = 0; i < bytes.Length - 1; i++)
			{
				if (bytes[i] == tag && bytes[i + 1] == value)
				{
					return true;
				}
			}

			return false;
		}
	}
}
