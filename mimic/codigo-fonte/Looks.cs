using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class Looks
	{
		public class Run
		{
			public Dictionary<string, string> env = new Dictionary<string, string>();

			public string placed = "";
		}

		private const string Fx = "// Arcade Hub - efeitos de tela (CRT, Nitido, Vivido, Filme). Escritos para o Arcade Hub.\nuniform float AH_Timer < source = \"timer\"; >;\ntexture AH_BackBufferTex : COLOR;\nsampler AH_BackBuffer { Texture = AH_BackBufferTex; };\n\nvoid AH_VS(in uint id : SV_VertexID, out float4 pos : SV_Position, out float2 uv : TEXCOORD)\n{\n    uv.x = (id == 2) ? 2.0 : 0.0;\n    uv.y = (id == 1) ? 2.0 : 0.0;\n    pos = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);\n}\n\nfloat3 AH_Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)).xxx; }\n\n// CRT: tela levemente curva, linhas de varredura (240 linhas, como no N64), máscara RGB e cantos escuros.\nfloat4 PS_AH_CRT(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float2 c = uv - 0.5;\n    float r2 = dot(c, c);\n    float2 cuv = 0.5 + c * (1.0 + 0.10 * r2);\n    if (cuv.x < 0.0 || cuv.x > 1.0 || cuv.y < 0.0 || cuv.y > 1.0) return float4(0.0, 0.0, 0.0, 1.0);\n    float3 col = tex2D(AH_BackBuffer, cuv).rgb;\n    float scan = 0.72 + 0.28 * cos(cuv.y * 240.0 * 6.2831853);\n    col *= scan;\n    float m = fmod(pos.x, 3.0);\n    float3 mask = m < 1.0 ? float3(1.08, 0.94, 0.94) : (m < 2.0 ? float3(0.94, 1.08, 0.94) : float3(0.94, 0.94, 1.08));\n    col *= mask;\n    col *= 1.0 - 0.9 * r2;\n    col *= 1.18;\n    return float4(saturate(col), 1.0);\n}\n\n// Nitido: realça os contornos de leve.\nfloat4 PS_AH_Sharp(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float2 px = float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT);\n    float3 col = tex2D(AH_BackBuffer, uv).rgb;\n    float3 blur = (tex2D(AH_BackBuffer, uv + float2(px.x, 0)).rgb + tex2D(AH_BackBuffer, uv - float2(px.x, 0)).rgb +\n                   tex2D(AH_BackBuffer, uv + float2(0, px.y)).rgb + tex2D(AH_BackBuffer, uv - float2(0, px.y)).rgb) * 0.25;\n    col += clamp(col - blur, -0.08, 0.08) * 1.6;\n    return float4(saturate(col), 1.0);\n}\n\n// Vivido: mais cor e contraste.\nfloat4 PS_AH_Vivid(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float3 col = tex2D(AH_BackBuffer, uv).rgb;\n    col = lerp(AH_Luma(col), col, 1.3);\n    col = (col - 0.5) * 1.08 + 0.5;\n    return float4(saturate(col), 1.0);\n}\n\n// Filme: tom quente, contraste suave e granulação.\nfloat4 PS_AH_Film(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float3 col = tex2D(AH_BackBuffer, uv).rgb;\n    col = lerp(AH_Luma(col), col, 0.85) * float3(1.06, 1.0, 0.92);\n    col = col * col * (3.0 - 2.0 * col) * 0.35 + col * 0.65;\n    float n = frac(sin(dot(pos.xy + AH_Timer * 0.001, float2(12.9898, 78.233))) * 43758.5453);\n    col += (n - 0.5) * 0.045;\n    float2 c = uv - 0.5;\n    col *= 1.0 - 0.45 * dot(c, c);\n    return float4(saturate(col), 1.0);\n}\n\ntechnique AH_CRT < ui_label = \"Arcade Hub: CRT\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_CRT; } }\ntechnique AH_Sharp < ui_label = \"Arcade Hub: Nitido\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_Sharp; } }\ntechnique AH_Vivid < ui_label = \"Arcade Hub: Vivido\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_Vivid; } }\ntechnique AH_Film < ui_label = \"Arcade Hub: Filme\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_Film; } }\n";

		private static readonly object gate = new object();

		public static readonly string[] Ids = new string[5] { "none", "crt", "sharp", "vivid", "film" };

		private static readonly Dictionary<string, string> techniques = new Dictionary<string, string>
		{
			{ "crt", "AH_CRT" },
			{ "sharp", "AH_Sharp" },
			{ "vivid", "AH_Vivid" },
			{ "film", "AH_Film" }
		};

		private static string Root
		{
			get
			{
				return Path.Combine(Store.Dir, "reshade");
			}
		}

		public static bool Ready()
		{
			if (File.Exists(Path.Combine(Root, "ReShade64.dll")))
			{
				return File.Exists(Path.Combine(Root, "ReShade32.dll"));
			}
			return false;
		}

		public static string Ensure()
		{
			lock (gate)
			{
				if (Ready())
				{
					return Root;
				}
				Directory.CreateDirectory(Root);
				string text = "";
				foreach (object item in Util.List(Util.ParseJson(Util.HttpText("https://api.github.com/repos/crosire/reshade/tags?per_page=10", 20000, new Dictionary<string, string> { { "Accept", "application/vnd.github+json" } }))))
				{
					string input = Util.S(Util.Dict(item), "name");
					Match match = Regex.Match(input, "^v(\\d+\\.\\d+\\.\\d+)$");
					if (match.Success)
					{
						text = match.Groups[1].Value;
						break;
					}
				}
				if (text.Length == 0)
				{
					throw new ApiException("Não consegui descobrir a versão atual do ReShade.", 502);
				}
				byte[] array = Util.Http("https://reshade.me/downloads/ReShade_Setup_" + text + ".exe", 120000, 67108864, null);
				int num = -1;
				for (int i = 0; i + 4 < array.Length; i += 512)
				{
					if (array[i] == 80 && array[i + 1] == 75 && array[i + 2] == 3 && array[i + 3] == 4)
					{
						num = i;
						break;
					}
				}
				if (num < 0)
				{
					throw new ApiException("O instalador do ReShade veio num formato desconhecido.", 502);
				}
				using (MemoryStream stream = new MemoryStream(array, num, array.Length - num))
				{
					using (ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Read))
					{
						string[] array2 = new string[2] { "ReShade64.dll", "ReShade32.dll" };
						foreach (string text2 in array2)
						{
							ZipArchiveEntry entry = zipArchive.GetEntry(text2);
							if (entry == null)
							{
								throw new ApiException("O instalador do ReShade não tem " + text2 + ".", 502);
							}
							entry.ExtractToFile(Path.Combine(Root, text2), true);
						}
					}
				}
				File.WriteAllText(Path.Combine(Root, "version.txt"), text);
				Store.Info("ReShade " + text + " baixado de reshade.me");
				WriteEffects();
				return Root;
			}
		}

		private static List<string> Imports(byte[] b, out bool x64)
		{
			x64 = true;
			List<string> list = new List<string>();
			try
			{
				int num = BitConverter.ToInt32(b, 60);
				if (num <= 0 || num + 256 > b.Length || b[num] != 80 || b[num + 1] != 69)
				{
					return list;
				}
				ushort num2 = BitConverter.ToUInt16(b, num + 4);
				x64 = num2 == 34404;
				int num3 = num + 24;
				bool flag = BitConverter.ToUInt16(b, num3) == 523;
				int num4 = num3 + (flag ? 112 : 96);
				int nsec = BitConverter.ToUInt16(b, num + 6);
				int secTable = num3 + BitConverter.ToUInt16(b, num + 20);
				Func<uint, int> func = (uint rva) =>
				{
					for (int i = 0; i < nsec; i++)
					{
						int num10 = secTable + i * 40;
						uint num11 = BitConverter.ToUInt32(b, num10 + 12);
						uint num12 = Math.Max(BitConverter.ToUInt32(b, num10 + 8), BitConverter.ToUInt32(b, num10 + 16));
						uint num13 = BitConverter.ToUInt32(b, num10 + 20);
						if (rva >= num11 && rva < num11 + num12)
						{
							return (int)(rva - num11 + num13);
						}
					}
					return -1;
				};
				Func<int, string> func2 = (int o) =>
				{
					if (o < 0 || o >= b.Length)
					{
						return "";
					}
					int i;
					for (i = o; i < b.Length && b[i] != 0 && i - o < 260; i++)
					{
					}
					return Encoding.ASCII.GetString(b, o, i - o).ToLowerInvariant();
				};
				int[][] array = new int[2][]
				{
					new int[3] { 1, 20, 12 },
					new int[3] { 13, 32, 4 }
				};
				foreach (int[] array2 in array)
				{
					uint num6 = BitConverter.ToUInt32(b, num4 + array2[0] * 8);
					int num7 = ((num6 == 0) ? (-1) : func(num6));
					int num8 = 0;
					for (; num7 >= 0; num7 += array2[1])
					{
						if (num8 >= 512)
						{
							break;
						}
						if (num7 + array2[1] > b.Length)
						{
							break;
						}
						uint num9 = BitConverter.ToUInt32(b, num7 + array2[2]);
						if (num9 == 0)
						{
							break;
						}
						string text = func2(func(num9));
						if (text.Length > 0)
						{
							list.Add(text);
						}
						num8++;
					}
				}
			}
			catch
			{
			}
			return list;
		}

		private static bool Has(byte[] b, string s)
		{
			byte[] bytes = Encoding.ASCII.GetBytes(s);
			for (int i = 0; i + bytes.Length <= b.Length; i++)
			{
				int j;
				for (j = 0; j < bytes.Length && (b[i + j] | 0x20) == (bytes[j] | 0x20); j++)
				{
				}
				if (j == bytes.Length)
				{
					return true;
				}
			}
			return false;
		}

		public static string Api(string exe, out bool x64)
		{
			byte[] b = File.ReadAllBytes(exe);
			List<string> imp = Imports(b, out x64);
			Func<string[], bool> func = (string[] names) => imp.Any((string i) => names.Contains(i));
			if (func(new string[5] { "d3d12.dll", "d3d11.dll", "dxgi.dll", "d3d10.dll", "d3d10_1.dll" }))
			{
				if (!Has(b, "vulkan-1.dll"))
				{
					return "dxgi";
				}
				return "both";
			}
			if (func(new string[1] { "vulkan-1.dll" }))
			{
				return "vulkan";
			}
			if (func(new string[1] { "opengl32.dll" }))
			{
				return "opengl";
			}
			if (func(new string[1] { "d3d9.dll" }))
			{
				return "d3d9";
			}
			bool flag = Has(b, "d3d12.dll") || Has(b, "d3d11.dll") || Has(b, "dxgi.dll");
			bool flag2 = Has(b, "vulkan-1.dll");
			if (flag && flag2)
			{
				return "both";
			}
			if (flag)
			{
				return "dxgi";
			}
			if (flag2)
			{
				return "vulkan";
			}
			if (Has(b, "d3d9.dll"))
			{
				return "d3d9";
			}
			if (Has(b, "opengl32.dll"))
			{
				return "opengl";
			}
			return "dxgi";
		}

		private static string Marker(string exe)
		{
			return Path.Combine(Path.GetDirectoryName(exe), ".arcadehub-reshade");
		}

		public static void Cleanup(string exe)
		{
			try
			{
				string path = Marker(exe);
				if (File.Exists(path))
				{
					string text = File.ReadAllText(path).Trim();
					if (text.Length > 0 && File.Exists(text) && Path.GetDirectoryName(text).Equals(Path.GetDirectoryName(exe), StringComparison.OrdinalIgnoreCase))
					{
						File.Delete(text);
					}
					File.Delete(path);
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Limpar ReShade: " + ex.Message);
			}
		}

		public static Run Prepare(string id, string exe, string look)
		{
			Run run = new Run();
			Cleanup(exe);
			string value;
			if (string.IsNullOrEmpty(look) || look == "none" || !techniques.TryGetValue(look, out value))
			{
				return run;
			}
			Ensure();
			WriteEffects();
			bool x;
			string text = Api(exe, out x);
			string text2 = Path.Combine(Root, x ? "ReShade64.dll" : "ReShade32.dll");
			string text3 = Path.Combine(Root, "jogos", Util.SafeFileName(id, 60));
			Directory.CreateDirectory(text3);
			string text4 = Path.Combine(text3, "ArcadeHubPreset.ini");
			File.WriteAllText(text4, "Techniques=" + value + "@AH_Looks.fx\r\nTechniqueSorting=" + value + "@AH_Looks.fx\r\n", Encoding.ASCII);
			File.WriteAllText(Path.Combine(text3, "ReShade.ini"), "[GENERAL]\r\nEffectSearchPaths=" + Path.Combine(Root, "efeitos") + "\r\nTextureSearchPaths=" + Path.Combine(Root, "efeitos") + "\r\nPresetPath=" + text4 + "\r\nPerformanceMode=1\r\nSkipLoadingDisabledEffects=1\r\n\r\n[OVERLAY]\r\nTutorialProgress=4\r\nShowFPS=0\r\nShowClock=0\r\n\r\n[INPUT]\r\nKeyOverlay=36,0,0,0\r\n", Encoding.ASCII);
			run.env["RESHADE_BASE_PATH_OVERRIDE"] = text3;
			if (text == "vulkan" || text == "both")
			{
				string text5 = Path.Combine(Root, "vulkan");
				Directory.CreateDirectory(text5);
				string contents = "{\"file_format_version\":\"1.0.0\",\"layer\":{\"name\":\"VK_LAYER_reshade\",\"type\":\"GLOBAL\",\"library_path\":\"" + text2.Replace("\\", "\\\\") + "\",\"api_version\":\"1.3.0\",\"implementation_version\":\"1\",\"description\":\"ReShade (Arcade Hub)\"}}";
				File.WriteAllText(Path.Combine(text5, x ? "ReShade64.json" : "ReShade32.json"), contents, Encoding.ASCII);
				run.env["VK_ADD_LAYER_PATH"] = text5;
				run.env["VK_INSTANCE_LAYERS"] = "VK_LAYER_reshade";
				run.env["VK_LOADER_LAYERS_ENABLE"] = "VK_LAYER_reshade";
				if (text == "vulkan")
				{
					return run;
				}
			}
			string text6;
			if (text == "opengl")
			{
				text6 = "opengl32.dll";
			}
			else
			{
				text6 = ((text == "d3d9") ? "d3d9.dll" : "dxgi.dll");
			}
			string text7 = Path.Combine(Path.GetDirectoryName(exe), text6);
			if (File.Exists(text7))
			{
				Store.Warn("Visual não aplicado em " + id + ": o port já tem um " + text6 + " próprio.");
				return run;
			}
			File.Copy(text2, text7);
			File.WriteAllText(Marker(exe), text7);
			run.placed = text7;
			return run;
		}

		private static void WriteEffects()
		{
			string text = Path.Combine(Root, "efeitos");
			Directory.CreateDirectory(text);
			File.WriteAllText(Path.Combine(text, "AH_Looks.fx"), "// Arcade Hub - efeitos de tela (CRT, Nitido, Vivido, Filme). Escritos para o Arcade Hub.\nuniform float AH_Timer < source = \"timer\"; >;\ntexture AH_BackBufferTex : COLOR;\nsampler AH_BackBuffer { Texture = AH_BackBufferTex; };\n\nvoid AH_VS(in uint id : SV_VertexID, out float4 pos : SV_Position, out float2 uv : TEXCOORD)\n{\n    uv.x = (id == 2) ? 2.0 : 0.0;\n    uv.y = (id == 1) ? 2.0 : 0.0;\n    pos = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);\n}\n\nfloat3 AH_Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)).xxx; }\n\n// CRT: tela levemente curva, linhas de varredura (240 linhas, como no N64), máscara RGB e cantos escuros.\nfloat4 PS_AH_CRT(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float2 c = uv - 0.5;\n    float r2 = dot(c, c);\n    float2 cuv = 0.5 + c * (1.0 + 0.10 * r2);\n    if (cuv.x < 0.0 || cuv.x > 1.0 || cuv.y < 0.0 || cuv.y > 1.0) return float4(0.0, 0.0, 0.0, 1.0);\n    float3 col = tex2D(AH_BackBuffer, cuv).rgb;\n    float scan = 0.72 + 0.28 * cos(cuv.y * 240.0 * 6.2831853);\n    col *= scan;\n    float m = fmod(pos.x, 3.0);\n    float3 mask = m < 1.0 ? float3(1.08, 0.94, 0.94) : (m < 2.0 ? float3(0.94, 1.08, 0.94) : float3(0.94, 0.94, 1.08));\n    col *= mask;\n    col *= 1.0 - 0.9 * r2;\n    col *= 1.18;\n    return float4(saturate(col), 1.0);\n}\n\n// Nitido: realça os contornos de leve.\nfloat4 PS_AH_Sharp(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float2 px = float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT);\n    float3 col = tex2D(AH_BackBuffer, uv).rgb;\n    float3 blur = (tex2D(AH_BackBuffer, uv + float2(px.x, 0)).rgb + tex2D(AH_BackBuffer, uv - float2(px.x, 0)).rgb +\n                   tex2D(AH_BackBuffer, uv + float2(0, px.y)).rgb + tex2D(AH_BackBuffer, uv - float2(0, px.y)).rgb) * 0.25;\n    col += clamp(col - blur, -0.08, 0.08) * 1.6;\n    return float4(saturate(col), 1.0);\n}\n\n// Vivido: mais cor e contraste.\nfloat4 PS_AH_Vivid(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float3 col = tex2D(AH_BackBuffer, uv).rgb;\n    col = lerp(AH_Luma(col), col, 1.3);\n    col = (col - 0.5) * 1.08 + 0.5;\n    return float4(saturate(col), 1.0);\n}\n\n// Filme: tom quente, contraste suave e granulação.\nfloat4 PS_AH_Film(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target\n{\n    float3 col = tex2D(AH_BackBuffer, uv).rgb;\n    col = lerp(AH_Luma(col), col, 0.85) * float3(1.06, 1.0, 0.92);\n    col = col * col * (3.0 - 2.0 * col) * 0.35 + col * 0.65;\n    float n = frac(sin(dot(pos.xy + AH_Timer * 0.001, float2(12.9898, 78.233))) * 43758.5453);\n    col += (n - 0.5) * 0.045;\n    float2 c = uv - 0.5;\n    col *= 1.0 - 0.45 * dot(c, c);\n    return float4(saturate(col), 1.0);\n}\n\ntechnique AH_CRT < ui_label = \"Arcade Hub: CRT\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_CRT; } }\ntechnique AH_Sharp < ui_label = \"Arcade Hub: Nitido\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_Sharp; } }\ntechnique AH_Vivid < ui_label = \"Arcade Hub: Vivido\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_Vivid; } }\ntechnique AH_Film < ui_label = \"Arcade Hub: Filme\"; > { pass { VertexShader = AH_VS; PixelShader = PS_AH_Film; } }\n", Encoding.ASCII);
		}
	}
}
