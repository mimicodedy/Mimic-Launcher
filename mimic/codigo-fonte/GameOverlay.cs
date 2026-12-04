using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ArcadeHub
{
	public class GameOverlay : Form
	{
		// texto no idioma escolhido no mimic (a interface avisa o idioma em /settings/set uiLang)
		public static string L(string pt, string en, string es)
		{
			string l = HubSettings.Get("uiLang");
			return l == "en" ? en : l == "es" ? es : pt;
		}

		private struct PT
		{
			public int x;

			public int y;

			public PT(int a, int b)
			{
				x = a;
				y = b;
			}
		}

		private struct SZ
		{
			public int cx;

			public int cy;

			public SZ(int a, int b)
			{
				cx = a;
				cy = b;
			}
		}

		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		private struct BLEND
		{
			public byte op;

			public byte flags;

			public byte alpha;

			public byte format;
		}

		private class Item
		{
			public string Key;

			public string Label;

			public string Sub;

			public bool Main;

			public bool Warn;

			public RectangleF Box;
		}

		private struct BMI
		{
			public int biSize;

			public int biWidth;

			public int biHeight;

			public short biPlanes;

			public short biBitCount;

			public int biCompression;

			public int biSizeImage;

			public int biXPelsPerMeter;

			public int biYPelsPerMeter;

			public int biClrUsed;

			public int biClrImportant;

			public int pad;
		}

		public static GameOverlay Current;

		private readonly string title;

		private readonly Func<double> seconds;

		private readonly List<Item> items = new List<Item>();

		private int sel;

		private bool quitAsked;

		private bool showForce;

		private string note = "";

		private byte alpha;

		private float t;

		private bool closing;

		private bool paused;

		private Action afterClose;

		private readonly Timer fade = new Timer();

		private readonly Timer clock = new Timer();

		private DateTime quitAt = DateTime.MinValue;

		public Action OnResume;

		public Action OnHub;

		public Action OnOpened;

		public Func<bool, string> OnQuit;

		private IntPtr memDC;

		private IntPtr dib;

		private IntPtr oldObj;

		private Bitmap canvas;

		private int cw;

		private int ch;

		private string lastClock = "";

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 524424;
				return createParams;
			}
		}

		protected override bool ShowWithoutActivation
		{
			get
			{
				return false;
			}
		}

		[DllImport("user32.dll")]
		private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT pptDst, ref SZ psize, IntPtr hdcSrc, ref PT pprSrc, int crKey, ref BLEND pblend, int dwFlags);

		[DllImport("user32.dll")]
		private static extern IntPtr GetDC(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

		[DllImport("gdi32.dll")]
		private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		private static extern IntPtr SelectObject(IntPtr hDC, IntPtr h);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteObject(IntPtr h);

		private GameOverlay(string title, Func<double> seconds, Rectangle bounds)
		{
			GameOverlay gameOverlay = this;
			this.title = title;
			this.seconds = seconds;
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			TopMost = true;
			StartPosition = FormStartPosition.Manual;
			Bounds = bounds;
			KeyPreview = true;
			Text = "mimic - menu do jogo";
			BuildItems();
			fade.Interval = 15;
			Timer timer = fade;
			EventHandler value = (object param0, EventArgs param1) =>
			{
				Step();
			};
			timer.Tick += value;
			clock.Interval = 1000;
			clock.Tick += (object param0, EventArgs param1) =>
			{
				if (gameOverlay.quitAt != DateTime.MinValue && !gameOverlay.showForce && (DateTime.UtcNow - gameOverlay.quitAt).TotalSeconds > 6.0)
				{
					gameOverlay.showForce = true;
					gameOverlay.note = L("O jogo não fechou. Ele pode estar pedindo confirmação na tela dele: volte ao jogo, ou force o fechamento.", "The game did not close. It may be asking for confirmation on its own screen: go back to it, or force close.", "El juego no se cerró. Puede estar pidiendo confirmación en su pantalla: vuelve al juego o fuerza el cierre.");
					gameOverlay.BuildItems();
					gameOverlay.Push();
				}
				else if (Fmt(seconds()) != gameOverlay.lastClock)
				{
					gameOverlay.Push();
				}
			};
		}

		public static void Open(string title, Func<double> seconds, Rectangle bounds, Action resume, Action hub, Func<bool, string> quit)
		{
			if (Current == null)
			{
				GameOverlay gameOverlay = new GameOverlay(title, seconds, bounds);
				gameOverlay.OnResume = resume;
				gameOverlay.OnHub = hub;
				gameOverlay.OnQuit = quit;
				Current = gameOverlay;
				gameOverlay.Show();
				gameOverlay.Push();
				gameOverlay.fade.Start();
				gameOverlay.clock.Start();
			}
		}

		public static void CloseIfOpen()
		{
			if (Current != null)
			{
				Current.Finish();
			}
		}

		private void Step()
		{
			t += (closing ? (-3f / 28f) : (1f / 12f));
			if (!closing && t >= 1f)
			{
				t = 1f;
				fade.Stop();
				Present();
				if (OnOpened != null)
				{
					Action onOpened = OnOpened;
					OnOpened = null;
					onOpened();
				}
			}
			else if (closing && t <= 0f)
			{
				t = 0f;
				fade.Stop();
				Action action = afterClose;
				Finish();
				if (action != null)
				{
					action();
				}
			}
			else
			{
				Present();
			}
		}

		private static float Ease(float x)
		{
			x = Math.Max(0f, Math.Min(1f, x));
			return 1f - (1f - x) * (1f - x) * (1f - x);
		}

		private void CloseAnimated(Action then)
		{
			if (!closing)
			{
				closing = true;
				afterClose = then;
				fade.Start();
			}
		}

		public void SetPaused(bool p)
		{
			paused = p;
			Push();
		}

		private void Finish()
		{
			fade.Stop();
			clock.Stop();
			if (Current == this)
			{
				Current = null;
			}
			FreeSurface();
			try
			{
				Close();
				Dispose();
			}
			catch
			{
			}
		}

		private void BuildItems()
		{
			items.Clear();
			items.Add(new Item
			{
				Key = "resume",
				Label = L("Voltar ao jogo", "Back to game", "Volver al juego"),
				Main = true
			});
			items.Add(new Item
			{
				Key = "hub",
				Label = L("Ir para o mimic", "Go to mimic", "Ir a mimic"),
				Sub = L("o jogo continua aberto", "the game stays open", "el juego sigue abierto")
			});
			items.Add(new Item
			{
				Key = "quit",
				Label = (quitAsked ? L("Confirmar: sair do jogo", "Confirm: quit game", "Confirmar: salir del juego") : L("Sair do jogo", "Quit game", "Salir del juego")),
				Warn = true
			});
			if (showForce)
			{
				items.Add(new Item
				{
					Key = "force",
					Label = L("Forçar fechamento", "Force close", "Forzar cierre"),
					Sub = L("o que não foi salvo no jogo se perde", "unsaved progress is lost", "se pierde lo que no se guardó"),
					Warn = true
				});
			}
			if (sel >= items.Count)
			{
				sel = items.Count - 1;
			}
		}

		private void Activate(Item it)
		{
			if (closing)
			{
				return;
			}
			if (it.Key == "resume")
			{
				if (OnResume != null)
				{
					OnResume();
				}
				CloseAnimated(null);
			}
			else if (it.Key == "hub")
			{
				if (OnHub != null)
				{
					OnHub();
				}
				CloseAnimated(null);
			}
			else if (it.Key == "quit")
			{
				if (!quitAsked)
				{
					quitAsked = true;
					note = L("O jogo recebe o pedido de fechar, como no X da janela (ele pode salvar antes).", "The game is asked to close, like the window X button (it can save first).", "El juego recibe la orden de cerrar, como la X de la ventana (puede guardar antes).");
					BuildItems();
					Push();
				}
				else
				{
					note = ((OnQuit != null) ? OnQuit(false) : "");
					quitAt = DateTime.UtcNow;
					Push();
				}
			}
			else if (it.Key == "force")
			{
				note = ((OnQuit != null) ? OnQuit(true) : "");
				Push();
			}
		}

		public void Resume()
		{
			Activate(items[0]);
		}

		public void Pad(string b)
		{
			switch (b)
			{
			case "up":
				Move(-1);
				break;
			case "down":
				Move(1);
				break;
			case "a":
				Activate(items[sel]);
				break;
			case "b":
				Resume();
				break;
			}
		}

		private new void Move(int d)
		{
			sel = (sel + d + items.Count) % items.Count;
			Push();
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Up || e.KeyCode == Keys.W || e.KeyCode == Keys.Left)
			{
				Move(-1);
			}
			else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.S || e.KeyCode == Keys.Right || e.KeyCode == Keys.Tab)
			{
				Move(1);
			}
			else if (e.KeyCode == Keys.Return || e.KeyCode == Keys.Space)
			{
				Activate(items[sel]);
			}
			else if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Back)
			{
				Resume();
			}
			e.Handled = true;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			for (int i = 0; i < items.Count; i++)
			{
				if (items[i].Box.Contains(e.Location))
				{
					if (sel != i)
					{
						sel = i;
						Push();
					}
					Cursor = Cursors.Hand;
					return;
				}
			}
			Cursor = Cursors.Default;
		}

		protected override void OnMouseClick(MouseEventArgs e)
		{
			for (int i = 0; i < items.Count; i++)
			{
				if (items[i].Box.Contains(e.Location))
				{
					sel = i;
					Activate(items[i]);
					break;
				}
			}
		}

		private static string Fmt(double s)
		{
			int num = (int)Math.Round(s / 60.0);
			if (s < 60.0)
			{
				return L("menos de 1 minuto", "less than 1 minute", "menos de 1 minuto");
			}
			if (num < 60)
			{
				return num + ((num == 1) ? (" " + L("minuto", "minute", "minuto")) : (" " + L("minutos", "minutes", "minutos")));
			}
			return num / 60 + "h" + ((num % 60 > 0) ? (" " + (num % 60).ToString("00") + "min") : "");
		}

		private static GraphicsPath Round(RectangleF r, float rad)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			float num = rad * 2f;
			graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		[DllImport("gdi32.dll")]
		private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BMI pbmi, uint usage, out IntPtr bits, IntPtr hSection, uint offset);

		private void Ensure()
		{
			if (canvas != null && cw == Width && ch == Height)
			{
				return;
			}
			FreeSurface();
			cw = Width;
			ch = Height;
			BMI pbmi = new BMI
			{
				biSize = 40,
				biWidth = cw,
				biHeight = -ch,
				biPlanes = 1,
				biBitCount = 32
			};
			IntPtr dC = GetDC(IntPtr.Zero);
			try
			{
				IntPtr bits;
				dib = CreateDIBSection(dC, ref pbmi, 0u, out bits, IntPtr.Zero, 0u);
				memDC = CreateCompatibleDC(dC);
				oldObj = SelectObject(memDC, dib);
				canvas = new Bitmap(cw, ch, cw * 4, PixelFormat.Format32bppPArgb, bits);
			}
			finally
			{
				ReleaseDC(IntPtr.Zero, dC);
			}
		}

		private void FreeSurface()
		{
			if (canvas != null)
			{
				canvas.Dispose();
				canvas = null;
			}
			if (memDC != IntPtr.Zero)
			{
				SelectObject(memDC, oldObj);
				DeleteDC(memDC);
				memDC = IntPtr.Zero;
			}
			if (dib != IntPtr.Zero)
			{
				DeleteObject(dib);
				dib = IntPtr.Zero;
			}
		}

		private void Push()
		{
			if (!IsDisposed && IsHandleCreated)
			{
				Ensure();
				Draw(canvas);
				Present();
			}
		}

		private void Present()
		{
			if (IsDisposed || !IsHandleCreated || memDC == IntPtr.Zero)
			{
				return;
			}
			alpha = (byte)(255f * Ease(t));
			IntPtr dC = GetDC(IntPtr.Zero);
			try
			{
				SZ psize = new SZ(cw, ch);
				PT pprSrc = new PT(0, 0);
				PT pptDst = new PT(Left, Top);
				BLEND pblend = new BLEND
				{
					op = 0,
					flags = 0,
					alpha = alpha,
					format = 1
				};
				UpdateLayeredWindow(Handle, dC, ref pptDst, ref psize, memDC, ref pprSrc, 0, ref pblend, 2);
			}
			finally
			{
				ReleaseDC(IntPtr.Zero, dC);
			}
		}

		public static void Preview(string title, int w, int h, string file)
		{
			GameOverlay gameOverlay = new GameOverlay(title, () => 1500.0, new Rectangle(0, 0, w, h));
			gameOverlay.t = 1f;
			gameOverlay.paused = true;
			using (Bitmap bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
			{
				gameOverlay.Draw(bitmap);
				bitmap.Save(file);
			}
		}

		private void Draw(Bitmap bmp)
		{
			int num = bmp.Width;
			int num2 = bmp.Height;
			float num3 = Math.Max(0.6f, (float)num2 / 1080f);
			float num4 = 0f;
			lastClock = Fmt(seconds());
			using (Graphics graphics = Graphics.FromImage(bmp))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
				graphics.Clear(Color.FromArgb(70, 0, 0, 0));
				float num5 = (float)num * 0.62f;
				using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(0f, 0f, num5, num2), Color.FromArgb(225, 8, 8, 12), Color.FromArgb(0, 8, 8, 12), 0f))
				{
					graphics.FillRectangle(brush, 0f, 0f, num5, num2);
				}
				float num6 = 72f * num3 + num4;
				float num7 = 440f * num3;
				float num8 = 58f * num3;
				float num9 = 10f * num3;
				int count = items.Count;
				float num10 = (float)num2 - 110f * num3 - (float)count * num8 - (float)(count - 1) * num9 - 40f * num3;
				using (Font font = new Font("Segoe UI", 10.5f * num3, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (Font font2 = new Font("Segoe UI", 58f * num3, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (Font font3 = new Font("Segoe UI", 18f * num3, FontStyle.Regular, GraphicsUnit.Pixel))
						{
							using (Font font4 = new Font("Segoe UI", 18f * num3, FontStyle.Bold, GraphicsUnit.Pixel))
							{
								using (Font font5 = new Font("Segoe UI", 13f * num3, FontStyle.Regular, GraphicsUnit.Pixel))
								{
									using (SolidBrush brush2 = new SolidBrush(Color.White))
									{
										using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(185, 255, 255, 255)))
										{
											float num11 = Math.Min(graphics.MeasureString(title, font2, (int)((float)num * 0.5f)).Height, (float)font2.Height * 2.2f);
											float num12 = num10 - 26f * num3 - (float)font3.Height - num11;
											graphics.DrawString(paused ? L("J O G O   P A U S A D O", "G A M E   P A U S E D", "J U E G O   E N   P A U S A") : L("J O G A N D O   A G O R A", "N O W   P L A Y I N G", "J U G A N D O   A H O R A"), font, brush3, num6, num12 - (float)font.Height - 8f * num3);
											graphics.DrawString(title, font2, brush2, new RectangleF(num6 - 3f * num3, num12, (float)num * 0.5f, num11));
											graphics.DrawString(L("Nesta sessão: ", "This session: ", "En esta sesión: ") + Fmt(seconds()), font3, brush3, num6, num12 + num11 + 2f * num3);
											for (int i = 0; i < count; i++)
											{
												Item item = items[i];
												bool flag = i == sel;
												RectangleF rectangleF = new RectangleF(num6 + (flag ? (6f * num3) : 0f), num10, num7, num8);
												item.Box = new RectangleF(num6, num10, num7 + 6f * num3, num8);
												Color color;
												if (item.Main)
												{
													color = (flag ? Color.FromArgb(255, 240, 33, 59) : Color.FromArgb(255, 217, 0, 27));   // vermelho mimic
												}
												else if (flag)
												{
													color = (((item.Warn && quitAsked && item.Key == "quit") || item.Key == "force") ? Color.FromArgb(255, 248, 113, 113) : Color.White);
												}
												else
												{
													color = Color.FromArgb(40, 255, 255, 255);
												}
												Color color2;
												if (item.Main)
												{
													color2 = Color.White;
												}
												else
												{
													color2 = (flag ? Color.FromArgb(255, 17, 17, 17) : Color.White);
												}
												using (GraphicsPath path = Round(rectangleF, 6f * num3))
												{
													using (SolidBrush brush4 = new SolidBrush(color))
													{
														graphics.FillPath(brush4, path);
													}
													if (flag)
													{
														using (Pen pen = new Pen(Color.FromArgb(90, 255, 255, 255), 3f * num3))
														{
															using (GraphicsPath path2 = Round(RectangleF.Inflate(rectangleF, 2.5f * num3, 2.5f * num3), 8f * num3))
															{
																graphics.DrawPath(pen, path2);
															}
														}
													}
												}
												float num13 = rectangleF.X + 22f * num3;
												using (SolidBrush brush5 = new SolidBrush(color2))
												{
													if (item.Main)
													{
														float num14 = rectangleF.Y + num8 / 2f;
														float num15 = num13;
														graphics.FillPolygon(brush5, new PointF[3]
														{
															new PointF(num15, num14 - 8f * num3),
															new PointF(num15, num14 + 8f * num3),
															new PointF(num15 + 13f * num3, num14)
														});
														num13 += 26f * num3;
													}
													if (string.IsNullOrEmpty(item.Sub))
													{
														graphics.DrawString(item.Label, font4, brush5, num13, rectangleF.Y + (num8 - (float)font4.Height) / 2f);
													}
													else
													{
														float num16 = (float)(font4.Height + font5.Height) - 2f * num3;
														float num17 = rectangleF.Y + (num8 - num16) / 2f;
														graphics.DrawString(item.Label, font4, brush5, num13, num17);
														using (SolidBrush brush6 = new SolidBrush(Color.FromArgb(165, color2.R, color2.G, color2.B)))
														{
															graphics.DrawString(item.Sub, font5, brush6, num13 + 1f, num17 + (float)font4.Height - 3f * num3);
														}
													}
												}
												num10 += num8 + num9;
											}
											num10 += 8f * num3;
											if (note.Length > 0)
											{
												graphics.DrawString(note, font5, brush3, new RectangleF(num6, num10, 520f * num3, font5.Height * 3));
												num10 += (float)(font5.Height * 2) + 8f * num3;
											}
											graphics.DrawString(L("Esc ou B/Bola volta ao jogo  ·  ↑ ↓ escolhe  ·  Enter ou A/X confirma", "Esc or B/Circle returns to the game  ·  ↑ ↓ choose  ·  Enter or A/Cross confirms", "Esc o B/Círculo vuelve al juego  ·  ↑ ↓ elige  ·  Enter o A/X confirma"), font5, new SolidBrush(Color.FromArgb(130, 255, 255, 255)), num6, (float)num2 - 64f * num3);
										}
									}
								}
							}
						}
					}
				}
			}
		}

		private void Apply(Bitmap bmp)
		{
			IntPtr dC = GetDC(IntPtr.Zero);
			IntPtr intPtr = CreateCompatibleDC(dC);
			IntPtr intPtr2 = IntPtr.Zero;
			IntPtr h = IntPtr.Zero;
			try
			{
				intPtr2 = bmp.GetHbitmap(Color.FromArgb(0));
				h = SelectObject(intPtr, intPtr2);
				SZ psize = new SZ(bmp.Width, bmp.Height);
				PT pprSrc = new PT(0, 0);
				PT pptDst = new PT(Left, Top);
				BLEND pblend = new BLEND
				{
					op = 0,
					flags = 0,
					alpha = alpha,
					format = 1
				};
				UpdateLayeredWindow(Handle, dC, ref pptDst, ref psize, intPtr, ref pprSrc, 0, ref pblend, 2);
			}
			finally
			{
				ReleaseDC(IntPtr.Zero, dC);
				if (intPtr2 != IntPtr.Zero)
				{
					SelectObject(intPtr, h);
					DeleteObject(intPtr2);
				}
				DeleteDC(intPtr);
			}
		}
	}
}
