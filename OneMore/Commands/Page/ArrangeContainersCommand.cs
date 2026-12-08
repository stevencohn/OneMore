//************************************************************************************************
// Copyright © 2021 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using River.OneMoreAddIn.Models;
	using System;
	using System.Collections.Generic;
	using System.Globalization;
	using System.Linq;
	using System.Threading.Tasks;
	using System.Xml.Linq;
	using Resx = Properties.Resources;


	/// <summary>
	/// Arrange containers on a page vertically or in columns
	/// </summary>
	internal class ArrangeContainersCommand : Command
	{
		private const double LeftMargin = 36.0;
		private const double BottomMargin = 36.0;
		private const double RightMargin = 20.0;
		private const double TopMargin = 86.0;
		private const double OverlapMargin = 40.0;

		private Page page;
		private XNamespace ns;
		private double topMargin;
		private double indent;


		public ArrangeContainersCommand()
		{
		}


		public override async Task Execute(params object[] args)
		{
			using var guard = EnterOnce();
			if (guard is null) { return; }

			await using var one = new OneNote(out page, out ns);

			if (!page.Root.Elements(ns + "Outline").Any())
			{
				ShowInfo(Resx.ArrangeContainersCommand_noContainers);
				return;
			}

			var selected = page.BodyOutlines
				.Where(e => e.Attribute("selected") is XAttribute a && (a.Value == "all" || a.Value == "partial"))
				.Where(e => HasGeometry(e, ns))
				.ToList();

			if (selected.Count > 1)
			{
				await AlignSelected(one, selected);
				return;
			}

			using var dialog = new ArrangeContainersDialog();
			if (dialog.ShowDialog(owner) != System.Windows.Forms.DialogResult.OK)
			{
				return;
			}

			FindTopMargin();

			indent = LeftMargin + dialog.Indent;

			var updated = dialog.Vertical
				? ArrangeVertical(dialog.PageWidth)
				: ArrangeFlow(dialog.Columns, dialog.PageWidth);

			if (updated)
			{
				await one.Update(page);
			}
			else
			{
				ShowInfo(Resx.ArrangeContainersCommand_noContainers);
			}
		}


		/// <summary>
		/// Determines whether the outline has both Position and Size elements; OneNote
		/// can return outlines missing one of them, which cannot be arranged.
		/// </summary>
		internal static bool HasGeometry(XElement outline, XNamespace ns)
		{
			return outline.Element(ns + "Position") is not null
				&& outline.Element(ns + "Size") is not null;
		}


		private void FindTopMargin()
		{
			// consider tagging bank
			var bank = page.Root.Elements(ns + "Outline").Elements(ns + "Meta")
				.Where(e => e.Attribute("name")?.Value.Equals(MetaNames.TaggingBank) == true)
				.Select(e => e.Parent)
				.FirstOrDefault();

			if (bank is null)
			{
				topMargin = TopMargin;
			}
			else
			{
				var y = 0.0;
				var h = 0.0;
				bank.Element(ns + "Position")?.GetAttributeValue("y", out y, 0.0);
				bank.Element(ns + "Size")?.GetAttributeValue("height", out h, 0.0);
				topMargin = Math.Max(y + h + 10, TopMargin);
			}
		}


		private bool ArrangeVertical(int pageWidth)
		{
			var containers = CollectContainers(page, ns);

			if (!containers.Any())
			{
				return false;
			}

			// find the topmost container position
			var yoffset = Math.Min(
				topMargin,
				containers.Select(e => e.Element(ns + "Position").GetAttributeDouble("y")).Min()
				);

			foreach (var container in containers)
			{
				var position = container.Element(ns + "Position");
				position.SetAttributeValue("x", indent.ToString(CultureInfo.InvariantCulture));
				position.SetAttributeValue("y", yoffset.ToString(CultureInfo.InvariantCulture));

				var size = container.Element(ns + "Size");

				if (pageWidth > 0)
				{
					size.SetAttributeValue("isSetByUser", "true");
					size.SetAttributeValue("width", pageWidth.ToString());
				}

				var height = size.GetAttributeDouble("height");
				yoffset += height + BottomMargin;
			}

			return true;
		}


		private bool ArrangeFlow(int columns, int pageWidth)
		{
			var containers = CollectContainers(page, ns);

			if (!containers.Any())
			{
				return false;
			}

			var xoffset = indent;

			// find the topmost container position
			var yoffset = Math.Min(
				topMargin,
				containers.Select(e => e.Element(ns + "Position").GetAttributeDouble("y")).Min()
				);

			int col = 1;
			double maxHeight = 0;
			double colwidth = (pageWidth / columns);
			double maxPageWidth = indent + pageWidth + (RightMargin * (columns - 1));

			foreach (var container in containers)
			{
				var size = container.Element(ns + "Size");
				var width = size.GetAttributeDouble("width");
				var height = size.GetAttributeDouble("height");

				if (height > maxHeight)
				{
					maxHeight = height;
				}

				// don't let containers extend too far off the page
				if ((col > columns) ||
					(col > 1 && (xoffset + width > maxPageWidth)))
				{
					xoffset = indent;
					yoffset += maxHeight + BottomMargin;
					maxHeight = height;
					col = 1;
				}

				var position = container.Element(ns + "Position");
				position.SetAttributeValue("x", xoffset.ToString(CultureInfo.InvariantCulture));
				position.SetAttributeValue("y", yoffset.ToString(CultureInfo.InvariantCulture));

				size.SetAttributeValue("width", colwidth.ToInvariantString());
				// must set both width and height for changes to take effect
				size.SetAttributeValue("height", (height + 0.001).ToInvariantString());
				size.SetAttributeValue("isSetByUser", "true");

				logger.WriteLine($"moved container to {indent} x {yoffset:N3}, size {width:N3} x {height:N3}");

				xoffset += Math.Max(width, colwidth) + RightMargin;
				col++;
			}

			return true;
		}


		private async Task AlignSelected(OneNote one, List<XElement> selected)
		{
			var allSelected = selected.Count == page.BodyOutlines.Count();

			using var dialog = new AlignContainersDialog(selected.Count, allSelected);
			if (dialog.ShowDialog(owner) != System.Windows.Forms.DialogResult.OK)
			{
				return;
			}

			var containers = dialog.ApplyToAll
				? CollectContainers(page, ns).ToList()
				: selected;

			if (AlignContainers(containers, dialog.Alignment, dialog.PreventOverlaps))
			{
				await one.Update(page);
			}
			else
			{
				ShowInfo(Resx.ArrangeContainersCommand_noContainers);
			}
		}


		// Aligns all but the anchor container to the anchor's edge. The anchor is the first
		// container in document order, except for Right alignment where it's the widest
		// container, so no other container's x can be pushed left of it. When preventOverlaps
		// is set, the other containers are also spaced out along the axis that alignment does
		// not lock, using each container's own size on that axis.
		private bool AlignContainers(
			List<XElement> containers, ContainerAlignment alignment, bool preventOverlaps)
		{
			if (containers.Count < 2)
			{
				return false;
			}

			// for Right, anchor on the widest container so no other container's computed x can
			// ever go negative (ties favor whichever is first in document order)
			var anchor = alignment == ContainerAlignment.Right
				? containers.OrderByDescending(c => c.Element(ns + "Size").GetAttributeDouble("width")).First()
				: containers[0];

			var others = containers.Where(c => c != anchor).ToList();

			var anchorPosition = anchor.Element(ns + "Position");
			var anchorSize = anchor.Element(ns + "Size");
			var anchorX = anchorPosition.GetAttributeDouble("x");
			var anchorY = anchorPosition.GetAttributeDouble("y");
			var anchorWidth = anchorSize.GetAttributeDouble("width");
			var anchorHeight = anchorSize.GetAttributeDouble("height");

			foreach (var container in others)
			{
				var position = container.Element(ns + "Position");

				if (alignment == ContainerAlignment.Top)
				{
					position.SetAttributeValue("y", anchorY.ToString(CultureInfo.InvariantCulture));
				}
				else
				{
					var size = container.Element(ns + "Size");
					var x = alignment == ContainerAlignment.Right
						? anchorX + anchorWidth - size.GetAttributeDouble("width")
						: anchorX;

					position.SetAttributeValue("x", x.ToString(CultureInfo.InvariantCulture));
				}
			}

			if (preventOverlaps)
			{
				if (alignment == ContainerAlignment.Top)
				{
					var xoffset = anchorX + anchorWidth + OverlapMargin;
					foreach (var container in others)
					{
						var position = container.Element(ns + "Position");
						var size = container.Element(ns + "Size");
						position.SetAttributeValue("x", xoffset.ToString(CultureInfo.InvariantCulture));
						xoffset += size.GetAttributeDouble("width") + OverlapMargin;
					}
				}
				else
				{
					var yoffset = anchorY + anchorHeight + OverlapMargin;
					foreach (var container in others)
					{
						var position = container.Element(ns + "Position");
						var size = container.Element(ns + "Size");
						position.SetAttributeValue("y", yoffset.ToString(CultureInfo.InvariantCulture));
						yoffset += size.GetAttributeDouble("height") + OverlapMargin;
					}
				}
			}

			return true;
		}


		// Collects a list of Outlines that have content, removing the last Outline if it
		// only has a single line of whitespace. OneNote sometimes appends an empty container
		// after Update for some reason.
		private IEnumerable<XElement> CollectContainers(Page page, XNamespace ns)
		{
			var outlines = new List<XElement>();
			foreach (var outline in page.BodyOutlines)
			{
				if (HasGeometry(outline, ns))
				{
					outlines.Add(outline);
				}
				else
				{
					logger.WriteLine(
						$"skipping outline {outline.Attribute("objectID")?.Value} without Position or Size");
				}
			}

			if (outlines.Count < 2)
			{
				// zero or one Outline; don't leave the page entirely empty
				return outlines;
			}

			// we only care about the last Outline...

			var index = outlines.Count - 1;
			var last = outlines[index];
			var blocks = last.Descendants(ns + "HTMLBlock");
			if (blocks.Any())
			{
				// HTMLBlock is content
				return outlines;
			}

			var paragraphs = last.Descendants(ns + "OE");
			if (!paragraphs.Any())
			{
				// remove empty Outline
				outlines.RemoveAt(index);
				return outlines;
			}

			// if Outline contains exactly one paragraph
			if (paragraphs.Count() == 1 &&
				paragraphs.First() is XElement paragraph)
			{
				var descendants = paragraph.Descendants();

				// contains Meta, Image, Table, or other non-text elements
				if (descendants.Any(e => e.Name.LocalName != "T"))
				{
					return outlines;
				}

				var text = descendants
					.Where(e => e.Name.LocalName == "T")
					.Nodes().OfType<XCData>()
					.Select(c => c.Value.Trim())
					.Aggregate((a, b) => $"{a}{b}");

				if (text?.Length == 0)
				{
					outlines.RemoveAt(index);
				}
			}

			return outlines;
		}
	}
}
