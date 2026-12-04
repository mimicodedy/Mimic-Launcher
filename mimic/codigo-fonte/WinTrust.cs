using System;
using System.Runtime.InteropServices;

namespace ArcadeHub
{
	internal static class WinTrust
	{
		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private class FileInfo
		{
			public uint cbStruct = (uint)Marshal.SizeOf(typeof(FileInfo));

			public string pcwszFilePath;

			public IntPtr hFile = IntPtr.Zero;

			public IntPtr pgKnownSubject = IntPtr.Zero;
		}

		[StructLayout(LayoutKind.Sequential)]
		private class Data
		{
			public uint cbStruct = (uint)Marshal.SizeOf(typeof(Data));

			public IntPtr pPolicyCallbackData = IntPtr.Zero;

			public IntPtr pSIPClientData = IntPtr.Zero;

			public uint dwUIChoice = 2u;

			public uint fdwRevocationChecks;

			public uint dwUnionChoice = 1u;

			public IntPtr pFile;

			public uint dwStateAction;

			public IntPtr hWVTStateData = IntPtr.Zero;

			public IntPtr pwszURLReference = IntPtr.Zero;

			public uint dwProvFlags;

			public uint dwUIContext;

			public IntPtr pSignatureSettings = IntPtr.Zero;
		}

		private static readonly Guid GenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

		[DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
		private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid action, Data data);

		public static int Verify(string file)
		{
			FileInfo fileInfo = new FileInfo();
			fileInfo.pcwszFilePath = file;
			FileInfo structure = fileInfo;
			IntPtr intPtr = Marshal.AllocHGlobal(Marshal.SizeOf(structure));
			try
			{
				Marshal.StructureToPtr(structure, intPtr, false);
				return WinVerifyTrust(new IntPtr(-1), GenericVerifyV2, new Data
				{
					pFile = intPtr
				});
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
		}
	}
}
