# Mimic Cloud — relatório de implementação

Data: 30/11/2026 · Base: mimic 2026.11.28 · Ponto de restauração: `_restore-points/antes-da-nuvem-propria-2026-11-30.zip` (o projeto não tinha controle de versão).

Legenda usada abaixo: **implementado** (código escrito e integrado) · **testado** (teste automatizado passando, com simulador quando indicado) · **depende de registro** (precisa do `oauth-clients.json` do desenvolvedor para ser testado contra as APIs reais).

## 1. Arquitetura anterior

- C# (.NET Framework 4.8, compilado com `csc`, só C# 5), WinForms + WebView2, interface HTML/JS servida pela ponte local `127.0.0.1:47831`.
- `Cloud.cs` misturava dois modos: **pasta** (gravava em `<Google Drive/OneDrive para PC>\Arcade Hub\saves`, exigindo os apps instalados e detectando-os por registro/processo) e **API** (OAuth com PKCE, mas o *jogador* tinha que colar client IDs nas Configurações; porta fixa; sem `id_token`/nonce; histórico só por nome de arquivo; fila em memória).
- ID dos jogos de ROM = hash do **caminho absoluto** → o mesmo jogo em pastas diferentes de dois PCs não compartilhava save.

## 2. Nova arquitetura

```
Interface (4-mimic-nuvem.js) ──► Ponte local (/mimic/*) ──► MimicCloud (fachada)
                                                            ├─ Mimic Identity (MimicIdentity.cs): OAuth2 + OIDC, PKCE S256, state, nonce, JWKS, loopback dinâmico
                                                            ├─ Contas (MimicAccount.cs): conta ativa, convidado, isolamento por pasta, LocalDb, dispositivo, notificações
                                                            ├─ Sync Engine (SyncQueue.cs): fila persistente, deduplicação, backoff+jitter, Retry-After, disjuntor
                                                            ├─ Game Saves + Conflict Manager (SaveSync.cs)
                                                            ├─ Gallery (Gallery.cs + Screenshots.cs)
                                                            ├─ Biblioteca/Perfil/Estatísticas/Dispositivos (LibrarySync.cs)
                                                            └─ ICloudProvider (CloudCore.cs) ─► GoogleDriveProvider · OneDriveProvider · LocalStorageProvider (CloudProviders.cs)
```

Estrutura lógica na conta do jogador:

```
Account/profile.json            Library/library.json           Statistics/playtime/<dispositivo>.json
Avatars/<id>.png                Devices/<dispositivo>.json
Saves/<chave>/manifest.json     Saves/<chave>/versions/<versão>.zip
Screenshots/<chave>/<id>.png|jpg   Screenshots/<chave>/thumbs/<id>.jpg   Screenshots/_index/<dispositivo>.json
```

- Google: tudo na `appDataFolder` (plana). Cada arquivo leva em `appProperties` o hash do caminho lógico e da pasta — busca exata, nome repetido nunca é confundido.
- OneDrive: `/me/drive/special/approot` com caminhos reais.
- Chave do jogo na nuvem: ROMs = `rom-<sistema>-<nome do arquivo>-<hash>` (mesmo arquivo em pastas diferentes = mesmo save; região/revisão diferente = outro save); ports/lojas mantêm o id.
- Saves: versão nova é **imutável**; só depois de conferir o hash e de confirmar que o manifesto não mudou (If-Match no OneDrive; comparação de `version` no Drive) o manifesto passa a apontar para ela. Retenção: atual + N anteriores (padrão 3) + protegidas.
- Comparação de **três vias** (base sincronizada × local × nuvem) por impressão digital SHA-256 — não depende do relógio do PC.

## 3. Arquivos

**Criados (C#):** `CloudCore.cs`, `CloudProviders.cs`, `MimicIdentity.cs`, `MimicAccount.cs`, `SyncQueue.cs`, `SaveSync.cs`, `Gallery.cs`, `LibrarySync.cs`, `MimicCloud.cs`, `testes/TestesNuvem.cs`
**Criados (interface/docs):** `assets/js/4-mimic-nuvem.js`, `assets/css/mimic-nuvem.css`, `assets/privacidade.html`, `docs/CLOUD_SETUP.md`, este relatório, `oauth-clients.example.json`
**Modificados:** `Bridge.cs` (rotas `/mimic/*`, imagens da galeria, removidas `/cloud/*` e o callback na porta fixa), `SaveBackups.cs` (envio pela nova fila, backups de conflito protegidos da limpeza, espera os arquivos estabilizarem ao fechar o jogo), `Screenshots.cs` (atalho configurável, PNG/JPEG, só captura a janela do jogo, galeria), `Playtime.cs`, `GameSession.cs`, `HubSettings.cs` (removidos os campos de client ID do jogador), `Notices.cs`, `Program.cs`, `Compilar.ps1` (`-Saida`), `Empacotar.ps1` (inclui `oauth-clients.json`), `testes/Testes.cs`, `testes/Testar.ps1` (`-Exe`, dados em pasta temporária), `PASSOS-QUE-DEPENDEM-DE-VOCE.md`, `mimic.html`, `2b-fronts-e-visual.js`, `2d-config-audio-limpeza.js`, `3-extras.js`, `6-boas-vindas.js`
**Removidos (guardados no ponto de restauração):** `Cloud.cs`, `assets/js/4-cloud.js`

**Dependências adicionadas:** `Microsoft.VisualBasic.dll` (do próprio .NET Framework; envia imagens apagadas para a Lixeira). Nenhum pacote externo, nenhum serviço pago.
**Dependências removidas:** detecção do Google Drive/OneDrive para PC, `OneDriveSetup.exe`, janela de login com perfil de navegador próprio.

## 4. Banco local

O projeto não tem SQLite (exigiria DLL nativa e download de pacote). O `LocalDb` segue o padrão que o mimic já usava (JSON com gravação atômica), agora **por conta** (`<dados>\accounts\<chave>\db`), com versão de esquema e migrações numeradas. Tabelas: `account, profile, preferences, cloud_files, save_state, sync_queue, sync_history, sync_conflicts, screenshot_sync, library_state, devices, notifications, meta`. Binários nunca vão para o banco. Credenciais ficam fora dele, em `credentials.bin` cifrado com DPAPI (usuário do Windows).

## 5. Migração

- **Estado antigo** (`cloud/state.json`, “já sincronizado”) vira a base da comparação de três vias na primeira vez que uma conta abre. **Testado.**
- **Modo pasta antigo**: os `.zip` em `<pasta>\Arcade Hub\saves\<chave>` são lidos (a pasta vem do arquivo antigo do mimic ou é indicada pelo jogador em Mimic Cloud › Adicionar pasta antiga) e copiados para a nova estrutura. **Nada é apagado.** **Testado.**
- **API antiga**: importa os arquivos antigos da mesma conta (`appProperties.game` no Drive; `approot:/saves` no OneDrive). ⚠ A `appDataFolder` do Google e a pasta do app do OneDrive são **por registro de app**. Como na versão antiga cada jogador usava o *próprio* client ID, os dados antigos via API só aparecem se o novo registro for o mesmo — na prática, a importação garantida é a do modo pasta e dos backups locais (que já ficam no PC). **Implementado; não testável sem os registros antigos.**
- A credencial antiga (`cloud/token.bin`) não é apagada nem usada.

## 6. Testes

`powershell -ExecutionPolicy Bypass -File codigo-fonte\testes\Testar.ps1 -Exe <mimic.exe>` → **166 ok, 0 falhas** (26 antigos + 140 novos). Rodam numa pasta temporária, sem tocar nos dados reais.

Cobertura dos 35 cenários pedidos:

| # | Cenário | Situação |
|---|---|---|
| 1, 2 | Primeiro login Google / Microsoft | Testado com navegador e provedor **simulados** (loopback real, PKCE, troca de código, `id_token` RS256 validado). Real: depende de registro |
| 3, 4 | Criar / recuperar perfil | Testado (pasta local como nuvem) e conferido na interface |
| 5 | Convidado | Testado + interface |
| 6, 7, 31 | Renovação / revogação | Testado (refresh simulado, `invalid_grant`) |
| 8 | Login cancelado / recusado | Testado |
| 9–13 | Captura, envio, atualização, restauração, versão anterior | Testado (local + simuladores do Drive e do OneDrive) |
| 14 | Save corrompido | Testado (hash não confere → recusado, local intacto) |
| 15, 16 | Envio / download interrompidos | Testado (inclusive envio retomável do Drive com queda no meio) |
| 17 | Dois PCs em conflito | Testado (detecção, “decidir depois”, manter os dois, usar o da nuvem) |
| 18, 19 | Offline / reconexão | Testado |
| 20, 21 | Armazenamento cheio / limite da API | Testado (inclusive 429 + `Retry-After`) |
| 22 | Captura de screenshot | Parcial: registro, miniatura e metadados testados com imagem gerada; o atalho em jogo real **não** foi exercitado |
| 23–25 | Upload, galeria em outro PC, exclusão | Testado |
| 26 | Migração da arquitetura antiga | Testado (modo pasta e estado) |
| 27 | Alternar contas | Testado (isolamento de pastas, filas e dados) |
| 28 | Biblioteca em PC novo | Testado (favoritos, coleções, jogos não instalados; mesclagem de edições offline) |
| 29 | Falha ao gravar o manifesto | Testado |
| 30 | App fechado no meio | Testado |
| 32 | Arquivo apagado pelo usuário | Testado (manifesto e/ou versões apagados) |
| 33 | Zip malicioso | Testado (zip slip e executável) |
| 34 | Dados preservados após atualização | Testado (migração do banco local) |
| 35 | PC sem apps de sincronização | Coberto por desenho (nenhum código depende deles) e teste de ausência do tipo antigo |

Interface conferida numa instância **isolada** (modo portátil em pasta temporária, já apagada): entrada, login não configurado, convidado, criação de perfil, Perfil, Galeria (grade, visualizador, favorito), Mimic Cloud, Configurações, rotas de saves e recusas de segurança. Sem erros no console.

## 7. Limitações e pendências

- **Nada foi testado contra as APIs reais**: falta o registro OAuth (`docs/CLOUD_SETUP.md`). Os simuladores reproduzem o protocolo documentado, não o comportamento exato dos servidores.
- Google Drive v3 não aceita `If-Match` em `files.update`: o mimic compara o campo `version` antes de gravar (sobra uma janela pequena de corrida; conflitos posteriores continuam sendo detectados pela comparação de três vias). O OneDrive usa `If-Match` de verdade.
- QuickXorHash do OneDrive conferido só com o vetor vazio; se não bater, o mimic baixa de volta e compara SHA-256 (gasta banda, nunca aceita envio errado).
- Não implementado: preferência “enviar em conexões limitadas” (detectar rede tarifada exige WinRT), sincronização durante a partida (o padrão pedido é depois de fechar), compartilhamento pela janela de compartilhar do Windows (há copiar, abrir, mostrar na pasta e exportar), sincronização de lista de desejos, status de conclusão, notas e arte personalizada (o launcher não tem esses recursos hoje), contagem de conquistas no perfil (não há dado agregado — o bloco foi omitido em vez de inventado).
- Captura usa cópia da tela (GDI): jogos em tela cheia exclusiva ou com proteção podem sair pretos — o mimic detecta imagem escura e avisa. Quando o processo do jogo é desconhecido, a captura é recusada só para janelas claramente não-jogo (navegadores, chat, Explorer, o próprio mimic).
- A mesclagem da biblioteca usa horário (último a escrever vence por item); relógio muito errado pode inverter a ordem de duas edições do mesmo item. Saves não dependem de relógio.
- Novas telas só em português (as traduções en/es do mimic não foram estendidas).
- `Cloud.cs` antigo foi removido antes da validação real (porque ela depende do registro); o código está no ponto de restauração.

## 8. Riscos de segurança considerados

Tokens nunca chegam à interface nem aos logs (redação automática); credenciais cifradas por DPAPI; listener de login só em loopback, porta dinâmica, `state` obrigatório, fechado ao terminar; `id_token` com assinatura, emissor, audiência, validade e nonce conferidos; só HTTPS para hosts conhecidos; token nunca enviado ao host de download/envio do OneDrive; caminhos lógicos validados; zip slip, executáveis e limites de tamanho na restauração; exclusões na nuvem só por retenção ou pedido explícito (com palavra de confirmação para apagar tudo). Risco residual: o `client_secret` do Google para apps desktop é público por natureza (mitigado por PKCE).

## 9. Como executar e publicar

1. Testes: `powershell -ExecutionPolicy Bypass -File codigo-fonte\testes\Testar.ps1 -Exe <mimic.exe>`
2. Compilar sem instalar: `Compilar.ps1 -Saida C:\pasta` · Compilar e instalar: `Compilar.ps1` (fecha o mimic aberto e troca o `mimic.exe`).
3. Registrar os apps e criar `oauth-clients.json` (`docs/CLOUD_SETUP.md`), seguir o roteiro de teste real.
4. Publicar a política de privacidade (preencher o contato) e empacotar com `Empacotar.ps1`.
