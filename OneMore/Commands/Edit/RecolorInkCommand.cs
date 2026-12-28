//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using River.OneMoreAddIn.Models;
	using System;
    using System.Drawing;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using System.Windows.Forms;
    using System.Windows.Ink;
    using System.Xml.Linq;
	using Resx = Properties.Resources;


	/// <summary>
	/// Select a new color and apply it to all selected ink drawings on a OneNote page.
	/// </summary>
	/// <remarks>
	/// This command is typically used to recolor ink strokes that are currently selected in
	/// the OneNote page. It prompts the user with a color selection dialog and updates the color
	/// of all matching ink strokes if a new color is chosen. The command does not perform any
	/// action if no ink drawings are selected or if the user cancels the color selection.
	/// </remarks>
	internal class RecolorInkCommand : Command
    {
		private Page page;


		public RecolorInkCommand()
        {
		}


        public override async Task Execute(params object[] args)
        {
			await using var one = new OneNote(out page, out var ns, OneNote.PageDetail.All);

			var ink = page.Root.Descendants(ns + "InkDrawing")
                .FirstOrDefault(e => e.Attributes("selected").Any(a => a.Value == "all"));

			if (ink is null)
			{
				logger.WriteLine("no ink drawing selected");
				UI.MoreMessageBox.ShowError(owner, Resx.RecolorInkCommand_noselection);
                return;
			}

            var strokes = DeserializeInkFromBase64(ink.Element(ns + "Data").Value);
            if (strokes.Count == 0)
            {
				logger.WriteLine("no strokes found in selection");
				UI.MoreMessageBox.ShowError(owner, Resx.RecolorInkCommand_noselection);
				return;
            }

			var badColor = strokes[0].DrawingAttributes.Color;

			var color = GetNewColor(Color.FromArgb(badColor.A, badColor.R, badColor.G, badColor.B));
			if (color == Color.Empty)
			{
				logger.WriteLine("color selection cancelled");
				return;
			}

			var count = Recolor(page, badColor, color);
			if (count > 0)
			{
				logger.WriteLine($"recoloring ink strokes in {count} drawings");
				await one.Update(page);
			}
		}


		private Color GetNewColor(Color sampleColor)
		{
			if (!Native.GetCursorPos(out var location))
			{
				location = new Native.Point() { X = 100, Y = 100 };
			}

			// adjust for offset of context menu item that invokes this command
			location.Y -= SystemInformation.MenuHeight * 4;
			location.X -= 30;

			// the page background determines how OneNote renders the color
			var pageColor = page.GetPageColor(out var pageAutomatic, out var pageBlack);
			if (pageAutomatic)
			{
				pageColor = pageBlack ? UI.BasicColors.BlackSmoke : Color.White;
			}

			using var picker = new UI.MoreColorPicker(pageColor,
				location.X, location.Y, "Select New Color")
			{
				Color = sampleColor,
				AutomaticVisible = false
			};

			// use the elevator to force the picker to top-most first time used
			// otherwise, it will be hidden by the OneMore window
			using var elevator = new UI.WindowElevator(picker);
			var result = elevator.ShowDialog(owner);
			return result == DialogResult.OK ? picker.Color : Color.Empty;
		}


		internal static int Recolor(
			Page page, System.Windows.Media.Color badColor, Color color)
		{
			var goodColor = new System.Windows.Media.Color
			{
				// the picker is always opaque; highlighter strokes are not
				A = badColor.A,
				R = color.R,
				G = color.G,
				B = color.B
			};

			var ns = page.Namespace;
			var count = 0;

			var drawings = page.Root.Descendants(ns + "InkDrawing");
			foreach (var drawing in drawings)
			{
				var data = drawing.Element(ns + "Data").Value;
				var strokes = DeserializeInkFromBase64(data);
				var mod = false;

				foreach (var stroke in strokes
					.Where(s => s.DrawingAttributes.Color == badColor))
				{
					stroke.DrawingAttributes.Color = goodColor;
					mod = true;
				}

				if (mod)
				{
					drawing.Element(ns + "Data").Value = SerializeToBase64(strokes);
					count++;
				}
			}

			return count;
		}


		private static StrokeCollection DeserializeInkFromBase64(string data)
		{
			if (string.IsNullOrWhiteSpace(data))
            {
                return new StrokeCollection();
            }

			// OneNote stores ink as base64-encoded ISF (Ink Serialized Format) 
			// StrokeCollection can directly read ISF 

			var bytes = Convert.FromBase64String(data);
            using var ms = new MemoryStream(bytes);
            return new StrokeCollection(ms);
        }


		private static string SerializeToBase64(StrokeCollection strokes)
		{
			KeepDefaultPenSize(strokes);

			// save as ISF (Ink Serialized Format) 
			using var ms = new MemoryStream();
            strokes.Save(ms);
            var bytes = ms.ToArray();
            return Convert.ToBase64String(bytes);
        }


		// The WPF serializer omits a pen width or height equal to the ISF default of
		// 25 HIMETRIC (0.25mm), but OneNote draws such a stroke as a hairline. Nudging
		// the value gets it written, and it still rounds to 25 in the saved ink
		private static void KeepDefaultPenSize(StrokeCollection strokes)
		{
			const double isfDefault = 25.0 * 96 / 2540;
			const double tolerance = 0.000001;
			const double nudge = 0.00001;

			foreach (var stroke in strokes)
			{
				var attributes = stroke.DrawingAttributes;
				if (Math.Abs(attributes.Width - isfDefault) < tolerance)
				{
					attributes.Width = isfDefault + nudge;
				}

				if (Math.Abs(attributes.Height - isfDefault) < tolerance)
				{
					attributes.Height = isfDefault + nudge;
				}
			}
		}
	}
}
