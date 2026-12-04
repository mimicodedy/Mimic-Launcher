using System;
using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace ArcadeHub
{
	// Faz o mimic fechar por completo:
	// - a porta da ponte (47831) não é herdada pelos programas que o mimic abre (jogos, emuladores, auxiliares),
	//   senão eles seguram a porta depois que o mimic fecha e ele não abre de novo;
	// - programas auxiliares ligados ao mimic (TieToHub) fecham junto com ele, mesmo se o mimic for encerrado à força.
	internal static class HubProcess
	{
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

		[DllImport("kernel32.dll")]
		private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass, ref ExtendedLimits info, uint size);

		[DllImport("kernel32.dll")]
		private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

		[DllImport("kernel32.dll")]
		private static extern bool CloseHandle(IntPtr h);

		[StructLayout(LayoutKind.Sequential)]
		private struct BasicLimits
		{
			public long PerProcessUserTimeLimit;
			public long PerJobUserTimeLimit;
			public uint LimitFlags;
			public UIntPtr MinimumWorkingSetSize;
			public UIntPtr MaximumWorkingSetSize;
			public uint ActiveProcessLimit;
			public UIntPtr Affinity;
			public uint PriorityClass;
			public uint SchedulingClass;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct IoCounters
		{
			public ulong a, b, c, d, e, f;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct ExtendedLimits
		{
			public BasicLimits Basic;
			public IoCounters Io;
			public UIntPtr ProcessMemoryLimit;
			public UIntPtr JobMemoryLimit;
			public UIntPtr PeakProcessMemoryUsed;
			public UIntPtr PeakJobMemoryUsed;
		}

		private static readonly object jobLock = new object();
		private static IntPtr job = IntPtr.Zero;

		public static void NoInherit(Socket s)
		{
			try
			{
				if (s != null) SetHandleInformation(s.Handle, 1u /* HANDLE_FLAG_INHERIT */, 0u);
			}
			catch
			{
			}
		}

		// O processo (e os que ele abrir depois) fecha quando o mimic fecha, de qualquer jeito que feche.
		public static void TieToHub(Process p)
		{
			if (p == null) return;
			try
			{
				lock (jobLock)
				{
					if (job == IntPtr.Zero)
					{
						IntPtr j = CreateJobObject(IntPtr.Zero, null);
						if (j == IntPtr.Zero) return;
						ExtendedLimits info = new ExtendedLimits();
						info.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
						if (!SetInformationJobObject(j, 9, ref info, (uint)Marshal.SizeOf(typeof(ExtendedLimits))))
						{
							CloseHandle(j);
							return;
						}
						job = j; // fica aberto até o mimic fechar; aí o Windows fecha tudo que está nele
					}
					AssignProcessToJobObject(job, p.Handle);
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}
	}
}
