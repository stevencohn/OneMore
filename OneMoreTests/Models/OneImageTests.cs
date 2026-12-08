//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.Models
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.Models;
	using System;
	using System.Drawing;
	using System.IO;
	using System.Xml.Linq;


	[TestClass]
	public class OneImageTests
	{
		private static OneImage Build(string data)
		{
			XNamespace ns = "http://schemas.microsoft.com/office/onenote/2013/onenote";
			var root = new XElement(ns + "Page",
				new XAttribute(XNamespace.Xmlns + OneNote.Prefix, ns),
				new XElement(ns + "Image",
					new XElement(ns + "Size",
						new XAttribute("width", "10.0"),
						new XAttribute("height", "10.0")),
					new XElement(ns + "Data", data)));

			return new OneImage(root.Element(ns + "Image"));
		}


		[TestMethod]
		public void TryReadImage_EmptyData_ReturnsNull()
		{
			Assert.IsNull(Build(string.Empty).TryReadImage());
		}


		[TestMethod]
		public void TryReadImage_UndecodableBytes_ReturnsNull()
		{
			var data = Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
			Assert.IsNull(Build(data).TryReadImage());
		}


		[TestMethod]
		public void TryReadImage_InvalidBase64_ReturnsNull()
		{
			Assert.IsNull(Build("not base64 !!").TryReadImage());
		}


		[TestMethod]
		public void TryReadImage_ValidPng_ReturnsImage()
		{
			using var bitmap = new Bitmap(10, 10);
			using var stream = new MemoryStream();
			bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);

			using var image = Build(Convert.ToBase64String(stream.ToArray())).TryReadImage();

			Assert.IsNotNull(image);
			Assert.AreEqual(10, image.Width);
		}
	}
}
