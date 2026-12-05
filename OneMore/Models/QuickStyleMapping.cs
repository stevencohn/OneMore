//************************************************************************************************
// Copyright © 2020 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Models
{
	using River.OneMoreAddIn.Styles;
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Xml.Linq;


	/// <summary>
	/// Used to copy and merge quick style definitions from one page to another, tracking
	/// index changes from page to page.
	/// </summary>
	public class QuickStyleMapping
	{
		/// <summary>
		/// Gets or sets the QuickStyleDef element. The setter is used to deep-clone the
		/// original so the source page is not affected when merging styles
		/// </summary>
		public XElement Element { get; set; }


		/// <summary>
		/// Gets the style definition for this quick style. Consumers that use this to copy
		/// or merge styles to a target page can update the style index for the target page
		/// </summary>
		public QuickStyleDef Style { get; private set; }


		/// <summary>
		/// Gets the index value of this quick style on the source page before it was
		/// mapped to the target page
		/// </summary>
		public string OriginalIndex { get; private set; }


		/// <summary>
		/// Gets or sets whether the appearance of this style must be applied directly to
		/// paragraphs because the target index refers to a different definition
		/// </summary>
		public bool IsInline { get; set; }


		/// <summary>
		/// Initializes a new instance from the given QuickStyleDef element
		/// </summary>
		/// <param name="element"></param>
		public QuickStyleMapping(XElement element)
		{
			Element = element;
			Style = new QuickStyleDef(element);
			OriginalIndex = Style.Index.ToString();
		}


		/// <summary>
		/// Applies the appearance of this quick style directly to the given paragraph.
		/// Styling already present on the paragraph takes precedence.
		/// </summary>
		/// <param name="paragraph">An OE element</param>
		public void ApplyInlineStyle(XElement paragraph)
		{
			var css = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

			AddDeclaration(css, "font-family", Element.Attribute("font")?.Value);

			var size = Element.Attribute("fontSize")?.Value;
			AddDeclaration(css, "font-size", size is null ? null : $"{size}pt");

			AddDeclaration(css, "color", Element.Attribute("fontColor")?.Value);
			AddDeclaration(css, "background", Element.Attribute("highlightColor")?.Value);

			// "off" values are explicit so the target quick style doesn't show through
			css["font-weight"] = Style.IsBold ? "bold" : "normal";
			css["font-style"] = Style.IsItalic ? "italic" : "normal";

			var decorations = new[]
			{
				Style.IsUnderline ? "underline" : null,
				Style.IsStrikethrough ? "line-through" : null
			};

			var decoration = string.Join(" ", decorations.Where(d => d is not null));
			css["text-decoration"] = decoration.Length == 0 ? "none" : decoration;

			var existing = paragraph.Attribute("style")?.Value ?? string.Empty;
			foreach (var declaration in existing.Split(';'))
			{
				var colon = declaration.IndexOf(':');
				if (colon > 0)
				{
					AddDeclaration(css,
						declaration.Substring(0, colon).Trim(),
						declaration.Substring(colon + 1).Trim());
				}
			}

			paragraph.SetAttributeValue("style",
				string.Join(";", css.Select(p => $"{p.Key}:{p.Value}")));

			CopyAttribute(paragraph, "spaceBefore");
			CopyAttribute(paragraph, "spaceAfter");
		}


		private static void AddDeclaration(
			Dictionary<string, string> css, string name, string value)
		{
			if (!string.IsNullOrEmpty(value) && value != StyleBase.Automatic)
			{
				css[name] = value;
			}
		}


		private void CopyAttribute(XElement paragraph, string name)
		{
			var value = Element.Attribute(name)?.Value;
			if (value is not null && paragraph.Attribute(name) is null)
			{
				paragraph.SetAttributeValue(name, value);
			}
		}
	}
}
