//************************************************************************************************
// Copyright © 2020 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using System.Threading.Tasks;


	/// <summary>
	/// Deletes the current footnote (by reference label or footnote context) and resequences
	/// remaining footnote on the page.
	/// </summary>
	internal class RemoveFootnoteCommand : Command
	{

		public RemoveFootnoteCommand()
		{
		}


		public override async Task Execute(params object[] args)
		{
			await using var one = new OneNote();
			var editor = await FootnoteEditor.Create(one);
			if (editor.ValidContext())
			{
				await editor.RemoveFootnote();
			}
		}
	}
}
