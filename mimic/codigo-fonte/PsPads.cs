// Arcade Hub - Controles de PlayStation (DualShock 4 e DualSense) no menu do jogo, sem precisar da Steam:
// lê o controle direto pelo Windows (HID), só enquanto um jogo aberto pelo mimic está rodando.
// Botão PS abre/fecha o menu; direcional ou analógico esquerdo mexem; X confirma; Bola volta.
// A leitura é compartilhada: o jogo continua recebendo o controle normalmente.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace ArcadeHub
{
	public static class PsPads
	{
		[StructLayout(LayoutKind.Sequential)] struct IfaceData { public int cbSize; public Guid cls; public int flags; public IntPtr reserved; }
		[StructLayout(LayoutKind.Sequential)] struct Attributes { public int Size; public ushort VendorID, ProductID, Version; }
		[StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved; public ushort a, b, c, d, e, f, g, h, i, j; }

		[DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
		[DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref Attributes a);
		[DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pd);
		[DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr pd);
		[DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pd, out Caps caps);
		[DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, uint flags);
		[DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, uint i, ref IfaceData d);
		[DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfaceData d, IntPtr detail, uint size, out uint req, IntPtr info);
		[DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
		[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tpl);

		static readonly HashSet<ushort> DS4 = new HashSet<ushort> { 0x05C4, 0x09CC, 0x0BA0 }, DualSense = new HashSet<ushort> { 0x0CE6, 0x0DF2 };
		static readonly HashSet<string> open = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		static int running;

		// chamado quando um jogo começa: procura controles agora e a cada 5 s (controle ligado depois)
		public static void Start()
		{
			if (Interlocked.CompareExchange(ref running, 1, 0) != 0) return;
			Thread t = new Thread(delegate ()
			{
				try { while (GameSession.Active) { Scan(); Thread.Sleep(5000); } }
				catch (Exception ex) { Store.Log(ex); }
				finally { Interlocked.Exchange(ref running, 0); }
			});
			t.IsBackground = true; t.Name = "ps-pads"; t.Start();
		}

		static void Scan()
		{
			Guid hid; HidD_GetHidGuid(out hid);
			IntPtr set = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, 0x12 /* PRESENT | DEVICEINTERFACE */);
			if (set == IntPtr.Zero || set == new IntPtr(-1)) return;
			try
			{
				for (uint i = 0; ; i++)
				{
					IfaceData d = new IfaceData(); d.cbSize = Marshal.SizeOf(typeof(IfaceData));
					if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref d)) break;
					uint req; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
					if (req == 0) continue;
					IntPtr buf = Marshal.AllocHGlobal((int)req);
					string path;
					try
					{
						Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
						if (!SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
						path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
					}
					finally { Marshal.FreeHGlobal(buf); }
					if (string.IsNullOrEmpty(path) || path.IndexOf("vid_054c", StringComparison.OrdinalIgnoreCase) < 0) continue;
					lock (open) { if (open.Contains(path)) continue; }
					TryOpen(path);
				}
			}
			finally { SetupDiDestroyDeviceInfoList(set); }
		}

		static void TryOpen(string path)
		{
			SafeFileHandle h = CreateFile(path, 0x80000000 /* GENERIC_READ */, 3 /* compartilhado */, IntPtr.Zero, 3, 0, IntPtr.Zero);
			if (h.IsInvalid) return;
			Attributes a = new Attributes(); a.Size = Marshal.SizeOf(typeof(Attributes));
			bool ds4 = false, dsense = false; int len = 0;
			if (HidD_GetAttributes(h, ref a) && a.VendorID == 0x054C) { ds4 = DS4.Contains(a.ProductID); dsense = DualSense.Contains(a.ProductID); }
			IntPtr pd;
			if ((ds4 || dsense) && HidD_GetPreparsedData(h, out pd)) { try { Caps c; if (HidP_GetCaps(pd, out c) == 0x00110000) len = c.InputReportByteLength; } finally { HidD_FreePreparsedData(pd); } }
			if (len < 10) { h.Dispose(); return; }
			lock (open) open.Add(path);
			bool isSense = dsense;
			Thread t = new Thread(delegate () { Read(path, h, len, isSense); });
			t.IsBackground = true; t.Name = "ps-pad"; t.Start();
		}

		static void Read(string path, SafeFileHandle h, int len, bool dualSense)
		{
			int last = 0;
			try
			{
				using (FileStream fs = new FileStream(h, FileAccess.Read, len, false))
				{
					byte[] b = new byte[len];
					while (GameSession.Active)
					{
						int n = fs.Read(b, 0, len);
						if (n < 10) continue;
						int bits = Parse(b, n, dualSense);
						if (bits < 0) continue;
						int pressed = bits & ~last; last = bits;
						if (pressed == 0) continue;
						if ((pressed & 16) != 0) { GameSession.OpenOverlay(); continue; }
						GameSession.OverlayPad((pressed & 1) != 0 ? "up" : (pressed & 2) != 0 ? "down" : (pressed & 4) != 0 ? "a" : "b");
					}
				}
			}
			catch (IOException) { }            // controle desligado
			catch (Exception ex) { Store.Log(ex); }
			finally { try { h.Dispose(); } catch { } lock (open) open.Remove(path); }
		}

		// bits: 1 cima · 2 baixo · 4 X (confirma) · 8 Bola (volta) · 16 PS
		static int Parse(byte[] b, int n, bool dualSense)
		{
			int stickY, btn, ps;
			if (dualSense && b[0] == 0x01 && n >= 64) { stickY = b[2]; btn = b[8]; ps = b[10]; }        // DualSense USB
			else if (dualSense && b[0] == 0x31 && n >= 64) { stickY = b[3]; btn = b[9]; ps = b[11]; }   // DualSense Bluetooth
			else if (b[0] == 0x11 && n >= 10) { stickY = b[4]; btn = b[7]; ps = b[9]; }                 // DualShock 4 Bluetooth
			else if (b[0] == 0x01) { stickY = b[2]; btn = b[5]; ps = b[7]; }                             // DualShock 4 USB / DualSense simples
			else return -1;
			int hat = btn & 0x0F;
			bool up = hat == 0 || hat == 1 || hat == 7 || stickY < 40, down = hat == 3 || hat == 4 || hat == 5 || stickY > 215;
			return (up ? 1 : 0) | (down ? 2 : 0) | ((btn & 0x20) != 0 ? 4 : 0) | ((btn & 0x40) != 0 ? 8 : 0) | ((ps & 1) != 0 ? 16 : 0);
		}
	}
}
