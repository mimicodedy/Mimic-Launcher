# O que depende de você

Estes três passos precisam da sua conta ou de compra no seu nome. O código já está pronto para cada um.

## 1. Publicar e ligar a atualização automática

1. Crie um repositório no GitHub, por exemplo `arcade-hub`.
2. Nesta pasta (`codigo-fonte`), crie o arquivo `publicacao.txt` com uma linha só, o endereço do repositório:
   `https://github.com/SEU-USUARIO/arcade-hub`
3. Rode o empacotamento:
   ```
   powershell -ExecutionPolicy Bypass -File codigo-fonte\Empacotar.ps1
   ```
4. No GitHub, crie uma *Release* com a tag `v<versão>` (a versão está em `HubInfo.cs`). Envie estes arquivos:
   - o instalador `ArcadeHub-Setup-<versão>.exe` (fica na pasta de cima);
   - `publicar\ArcadeHub-<versão>.zip`;
   - `publicar\atualizacao.json`;
   - se quiser, a versão portátil `publicar\ArcadeHub-Portatil-<versão>.zip`.

   A pasta `publicar` só é criada quando existe o `publicacao.txt` (ou rodando `Empacotar.ps1 -Publicar`). No dia a dia, o empacotamento só gera o instalador e não deixa cópias do Hub no projeto.
5. Em `Updater.cs`, coloque em `OfficialManifest` este endereço:
   `https://github.com/SEU-USUARIO/arcade-hub/releases/latest/download/atualizacao.json`
   Depois, compile e empacote de novo.

A partir daí, quem instalar recebe as próximas versões sozinho. O Hub confere o SHA-256 de cada pacote antes de aplicar.

## 2. Assinatura digital do instalador (tira o aviso do SmartScreen)

1. Compre um certificado de assinatura de código (*Code Signing*) de uma autoridade como Sectigo, DigiCert ou SSL.com. Custa de US$ 100 a 400 por ano. Para o aviso sumir na hora, precisa ser do tipo EV; com o comum, o aviso some aos poucos, conforme mais gente instala.
2. Com o certificado instalado no Windows, assine depois de empacotar:
   ```
   signtool sign /fd sha256 /tr http://timestamp.digicert.com /td sha256 /a ArcadeHub-Setup-<versão>.exe
   ```
   O `signtool` vem no Windows SDK.

## 3. Mimic Cloud: login com Google (Google Drive)

O mimic não depende mais do Google Drive para computador (o antigo “modo pasta” foi removido). O login e a sincronização falam direto com as APIs oficiais, mas só ficam ativos depois que **você** registra o app uma vez no Google Cloud e coloca os IDs públicos em `oauth-clients.json` ao lado do `mimic.exe`.

Passo a passo completo, escopos, modo de teste, publicação e roteiro de teste real: **`docs/CLOUD_SETUP.md`**.

Os jogadores não configuram nada: eles só clicam em “Continuar com Google”.
