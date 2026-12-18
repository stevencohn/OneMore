//************************************************************************************************
// Copyright © 2020 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using System.Threading.Tasks;


	/// <summary>
	/// Inserts a new footnote from the current cursor to a reference at the bottom of the page
	/// </summary>
	internal class AddFootnoteCommand : Command
	{

		public AddFootnoteCommand()
		{
		}


		public override async Task Execute(params object[] args)
		{
			await using var one = new OneNote();
			var editor = await FootnoteEditor.Create(one);
			if (editor.ValidContext())
			{
				await editor.AddFootnote();
			}
		}
	}
}
