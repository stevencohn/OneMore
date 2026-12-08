//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Tests.UI
{
	using Microsoft.VisualStudio.TestTools.UnitTesting;
	using River.OneMoreAddIn.UI;
	using System;
	using System.Threading;


	[TestClass]
	public class ProgressDialogTests
	{
		// ERR-229: the dialog's action runs off the UI thread and must not force handle
		// creation (or throw) before the dialog has been shown
		[TestMethod]
		public void UpdatesFromWorkerThread_BeforeHandle_DoNotCreateHandle()
		{
			Exception error = null;
			var created = true;

			var thread = new Thread(() =>
			{
				try
				{
					using var dialog = new ProgressDialog(10);

					Exception workerError = null;
					var worker = new Thread(() =>
					{
						try
						{
							dialog.SetMessage("working");
							dialog.SetHint("hint");
							dialog.Increment();
						}
						catch (Exception exc)
						{
							workerError = exc;
						}
					});

					worker.Start();
					worker.Join();

					created = dialog.IsHandleCreated;
					error = workerError;
				}
				catch (Exception exc)
				{
					error = exc;
				}
			});

			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();

			Assert.IsNull(error, error?.ToString());
			Assert.IsFalse(created, "worker thread must not create the dialog handle");
		}
	}
}
