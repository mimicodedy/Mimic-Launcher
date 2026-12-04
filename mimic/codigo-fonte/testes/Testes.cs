// Testes do Arcade Hub: funções que não dependem de rede nem de janela.
// Rodar: powershell -ExecutionPolicy Bypass -File codigo-fonte\testes\Testar.ps1
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ArcadeHub;

static class Testes
{
	static int ok, falhas;
	static void T(string nome, bool cond)
	{
		if (cond) { ok++; Console.WriteLine("  ok     " + nome); }
		else { falhas++; Console.WriteLine("  FALHOU " + nome); }
	}

	static int Main()
	{
		Console.OutputEncoding = Encoding.UTF8;
		// os testes nunca tocam nos dados reais do jogador: tudo vai para uma pasta temporária
		string dados = Path.Combine(Path.GetTempPath(), "mimic-testes-dados-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dados);
		Store.Dir = dados;
		Store.LogPath = Path.Combine(dados, "log.txt");
		Store.ProfilesPath = Path.Combine(dados, "profiles.json");
		Console.WriteLine("mimic " + HubInfo.Version);

		// versão no formato aaaa.mm.dd e posterior à 2026.11.25 (a versão antes das correções)
		T("versão no formato certo", System.Text.RegularExpressions.Regex.IsMatch(HubInfo.Version, @"^\d{4}\.\d{2}\.\d{2}$"));
		T("versão nova", string.CompareOrdinal(HubInfo.Version, "2026.11.25") > 0);

		// ids e nomes de arquivo seguros (nada de "..", barras ou caracteres inválidos)
		T("id válido", Util.ValidId("rport_perfectdark"));
		T("id com barra é recusado", !Util.ValidId("../x"));
		T("id vazio é recusado", !Util.ValidId(""));
		string sf = Util.SafeFileName("a/b\\c:d*e?f\"g<h>i|j", 120);
		T("nome de arquivo sem caracteres inválidos", sf.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
		T("nome de arquivo respeita o tamanho", Util.SafeFileName(new string('x', 300), 60).Length <= 60);

		// JSON
		Dictionary<string, object> d = Util.Dict(Util.ParseJson("{\"a\":\"1\",\"b\":true,\"c\":[1,2,3]}"));
		T("JSON: texto", Util.S(d, "a") == "1");
		T("JSON: verdadeiro/falso", Util.B(d, "b"));
		T("JSON: lista", Util.List(d["c"]).Count == 3);
		T("JSON: chave ausente vira texto vazio", Util.S(d, "nao-existe") == "");

		// títulos parecidos (usado para casar ROMs, capas e ports)
		T("títulos iguais pontuam mais que diferentes", Util.TitleScore("Super Mario 64", "Super Mario 64 (USA)") > Util.TitleScore("Super Mario 64", "Zelda"));
		T("Radar: mesma chave para variações do nome", Radar.GameKey("The Legend of Zelda: Ocarina of Time") == Radar.GameKey("Legend of Zelda, The - Ocarina of Time"));

		// CRC32 conhecido
		T("CRC32 de \"123456789\"", Crc.OfBytes(Encoding.ASCII.GetBytes("123456789")).Equals("cbf43926", StringComparison.OrdinalIgnoreCase));

		// gravação atômica (usada para configurações e biblioteca)
		string tmp = Path.Combine(Path.GetTempPath(), "arcadehub-teste-" + Guid.NewGuid().ToString("N") + ".json");
		try
		{
			Util.AtomicWrite(tmp, "{\"x\":\"1\"}");
			T("gravação atômica", Util.S(Util.ReadJsonObject(tmp), "x") == "1");
			Util.AtomicWrite(tmp, "{\"x\":\"2\"}");
			T("gravação atômica sobrescreve", Util.S(Util.ReadJsonObject(tmp), "x") == "2");
		}
		finally { try { File.Delete(tmp); } catch { } }

		// arquivo que não é zip não é tratado como zip
		string notZip = Path.Combine(Path.GetTempPath(), "arcadehub-teste-" + Guid.NewGuid().ToString("N") + ".zip");
		try { File.WriteAllText(notZip, "isto não é um zip"); T("arquivo falso não passa como zip", !ZipUtil.LooksLikeZip(notZip)); }
		finally { try { File.Delete(notZip); } catch { } }

		// menu do jogo: português é o padrão quando nenhum idioma foi escolhido
		T("menu do jogo em português por padrão", HubSettings.Get("uiLang") != "" || GameOverlay.L("pt", "en", "es") == "pt");

		// atalho do menu do jogo sempre é um dos 3 permitidos
		string hk = GameSession.HotkeyName;
		T("atalho do menu é válido", hk == "shift+esc" || hk == "shift+tab" || hk == "shift+f1");

		// catálogo de emulação: nomes no formato do No-Intro viram nomes normais; consoles sem repetição
		T("Emulação: \", The\" vai para a frente", EmuCatalog.NiceTitle("Legend of Zelda, The - A Link to the Past") == "The Legend of Zelda - A Link to the Past");
		T("Emulação: nome comum não muda", EmuCatalog.NiceTitle("Super Mario World") == "Super Mario World");
		T("Emulação: tira região e revisão", EmuCatalog.BaseName("Legend of Zelda, The (USA) Rev PRG0") == "Legend of Zelda, The");
		T("Emulação: \"Revenge\" não é revisão", EmuCatalog.BaseName("Montezuma's Revenge (USA)") == "Montezuma's Revenge");
		HashSet<string> ids = new HashSet<string>();
		bool unique = true; foreach (EmuCatalog.Sys s in EmuCatalog.Systems) unique &= ids.Add(s.id);
		T("Emulação: consoles sem repetição", unique && EmuCatalog.Systems.Count >= 40);

		// sem jogo aberto, não há sessão nem pausa
		T("sem jogo, sem sessão", !GameSession.Active);
		T("sem jogo, sem pausa", !GameSession.Paused);

		// Mimic Cloud (identidade, saves, galeria, biblioteca, falhas, migração, simuladores das APIs)
		TestesNuvem.Run(T);

		try { Directory.Delete(dados, true); } catch { }
		Console.WriteLine();
		Console.WriteLine(ok + " ok, " + falhas + " falha(s)");
		return falhas == 0 ? 0 : 1;
	}
}
