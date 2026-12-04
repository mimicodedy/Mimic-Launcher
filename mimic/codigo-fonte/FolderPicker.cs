// mimic — seletor de pasta moderno (o mesmo janelão do Explorador, com barra de endereço, favoritos e busca)
// no lugar do FolderBrowserDialog antigo (a "arvorezinha" difícil de usar).
using System;
using System.Runtime.InteropServices;

namespace ArcadeHub
{
	internal static class FolderPicker
	{
		[ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
		private class FileOpenDialogCom { }

		[ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IFileOpenDialog
		{
			[PreserveSig] int Show(IntPtr parent);
			void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
			void SetFileTypeIndex(uint iFileType);
			void GetFileTypeIndex(out uint piFileType);
			void Advise(IntPtr pfde, out uint pdwCookie);
			void Unadvise(uint dwCookie);
			void SetOptions(uint fos);
			void GetOptions(out uint pfos);
			void SetDefaultFolder(IShellItem psi);
			void SetFolder(IShellItem psi);
			void GetFolder(out IShellItem ppsi);
			void GetCurrentSelection(out IShellItem ppsi);
			void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
			void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
			void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
			void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
			void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
			void GetResult(out IShellItem ppsi);
			void AddPlace(IShellItem psi, int fdap);
			void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
			void Close(int hr);
			void SetClientGuid(ref Guid guid);
			void ClearClientData();
			void SetFilter(IntPtr pFilter);
			void GetResults(out IntPtr ppenum);
			void GetSelectedItems(out IntPtr ppsai);
		}

		[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IShellItem
		{
			void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
			void GetParent(out IShellItem ppsi);
			void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
			void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
			void Compare(IShellItem psi, uint hint, out int piOrder);
		}

		[DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
		private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellItem ppv);

		private const uint FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_PATHMUSTEXIST = 0x800, FOS_NOCHANGEDIR = 0x8;
		private const uint SIGDN_FILESYSPATH = 0x80058000;
		private const int ERROR_CANCELLED = unchecked((int)0x800704C7);

		// Devolve a pasta escolhida, "" se o jogador cancelou, ou null se o seletor moderno não está disponível.
		public static string Pick(IntPtr owner, string title, string startFolder)
		{
			IFileOpenDialog dlg;
			try { dlg = (IFileOpenDialog)new FileOpenDialogCom(); }
			catch (Exception ex) { Store.Log(ex); return null; }
			try
			{
				uint opts;
				dlg.GetOptions(out opts);
				dlg.SetOptions(opts | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST | FOS_NOCHANGEDIR);
				if (!string.IsNullOrEmpty(title)) dlg.SetTitle(title);
				dlg.SetOkButtonLabel("Escolher esta pasta");
				if (!string.IsNullOrEmpty(startFolder) && System.IO.Directory.Exists(startFolder))
				{
					try { IShellItem start; SHCreateItemFromParsingName(startFolder, IntPtr.Zero, typeof(IShellItem).GUID, out start); dlg.SetFolder(start); }
					catch (Exception ex) { Store.Log(ex); }
				}
				int hr = dlg.Show(owner);
				if (hr == ERROR_CANCELLED) return "";
				if (hr != 0) return "";
				IShellItem item;
				dlg.GetResult(out item);
				string path;
				item.GetDisplayName(SIGDN_FILESYSPATH, out path);
				return path ?? "";
			}
			finally { Marshal.ReleaseComObject(dlg); }
		}
	}
}
