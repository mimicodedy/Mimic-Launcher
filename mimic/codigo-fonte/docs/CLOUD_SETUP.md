# Mimic Cloud — configuração fora do código

O código do login e da nuvem está pronto, mas **só funciona de verdade depois que o desenvolvedor registra o app** no Google Cloud. Isso é feito **uma vez, pelo desenvolvedor** — o jogador nunca configura nada disso.

Enquanto o registro não existir, o mimic mostra “O login com Google ainda não foi ativado nesta versão” e tudo continua funcionando como convidado.

O resultado do registro vai num arquivo `oauth-clients.json` ao lado do `mimic.exe` (modelo: `codigo-fonte/oauth-clients.example.json`). O `Empacotar.ps1` inclui esse arquivo no instalador automaticamente.

```json
{
  "google":    { "client_id": "1234-abc.apps.googleusercontent.com", "client_secret": "GOCSPX-..." }
}
```

> Apps desktop são **clientes públicos**. O `client_secret` que o Google entrega para apps do tipo “Computador” não é confidencial (a própria documentação do Google diz isso) — o mimic usa PKCE e não depende dele para segurança. **Nunca** coloque aqui chaves de service account, segredos de app web ou chaves administrativas.

---

## Google (Google Drive)

Documentação oficial: [Drive API](https://developers.google.com/workspace/drive/api/guides/about-sdk) · [appDataFolder](https://developers.google.com/workspace/drive/api/guides/appdata) · [OAuth para apps desktop](https://developers.google.com/identity/protocols/oauth2/native-app) · [Cotas](https://developers.google.com/workspace/drive/api/guides/quotas)

1. **Projeto** — em <https://console.cloud.google.com>, crie um projeto (ex.: `mimic-launcher`). **Não** associe conta de faturamento.
2. **Ativar a API** — *APIs e serviços › Biblioteca › Google Drive API › Ativar*.
3. **Tela de consentimento OAuth** (*Google Auth Platform › Branding / Público*):
   - Tipo de usuário: **Externo**.
   - Nome do app: `mimic`; e-mail de suporte; logo (opcional — exige verificação de marca); link da página inicial e **da política de privacidade** (publique o conteúdo de `assets/privacidade.html` num endereço público e preencha o contato no fim dela).
   - Domínios autorizados: o domínio onde a política estiver publicada.
4. **Escopos** (*Acesso a dados*): adicione exatamente
   - `openid`, `.../auth/userinfo.email`, `.../auth/userinfo.profile`
   - `https://www.googleapis.com/auth/drive.appdata`
   - `https://www.googleapis.com/auth/drive.file` (só é pedido se o jogador usar “Exportar para o Google Drive”)

   Confira no Console a classificação atual de cada escopo. Escopos *sensíveis* ou *restritos* exigem verificação do app antes de liberar para o público; o mimic foi desenhado para **não** pedir `drive` (acesso total).
5. **Cliente OAuth** — *Clientes › Criar cliente › Tipo: App para computador*. Copie o **ID do cliente** e o **segredo** para o `oauth-clients.json`.
   - Não há URI de redirecionamento para cadastrar: apps desktop aceitam `http://127.0.0.1:<qualquer porta>`, que é o que o mimic usa (porta dinâmica, só durante o login).
6. **Usuários de teste** — enquanto o app estiver em *Teste*, só as contas cadastradas em *Público › Usuários de teste* conseguem entrar (limite de 100).
   - ⚠ No modo *Teste*, o Google faz o **refresh token expirar em 7 dias**. O mimic trata isso: mostra “Entre de novo” e mantém tudo local e na fila. Para uso real, publique.
7. **Publicar em produção** — *Público › Publicar app*. Dependendo dos escopos, o Google pede verificação (nome, domínio, política de privacidade, vídeo de demonstração). Até lá aparece o aviso de “app não verificado”.
8. **Limites e custo** — o mimic usa a Drive API no nível gratuito padrão do projeto. **Não habilite Cloud Billing nem níveis pagos.** Cada jogador usa a cota de armazenamento da própria conta. Acompanhe *APIs e serviços › Cotas*; se o limite do projeto for atingido, o mimic guarda tudo localmente, mostra “Limite atingido” e tenta de novo depois (respeitando `Retry-After`). Verifique as condições comerciais vigentes do Google antes de publicar — elas podem mudar.

## Microsoft (OneDrive) — fora desta versão

O login com Microsoft foi retirado da interface por decisão do produto: o mimic usa só o Google Drive. O código do `OneDriveProvider` continua no projeto (e nos testes com simulador), desligado — o `IdentityFlow` recusa qualquer provedor que não seja Google. Para reativar no futuro: registrar o app no Microsoft Entra (contas pessoais, cliente público, redirecionamento `http://localhost`, permissões delegadas `openid profile email offline_access Files.ReadWrite.AppFolder`), voltar a aceitar `onedrive` em `IdentityFlow.Start` e devolver os botões na interface.

---

## Roteiro de teste real (depois do registro)

Os testes automatizados (`codigo-fonte/testes/Testar.ps1`) usam **simuladores** das APIs e uma pasta local como “nuvem”. Eles não substituem estes testes contra as contas reais:

1. Compile e instale (`Compilar.ps1`), com `oauth-clients.json` ao lado do `mimic.exe`.
2. **Primeiro login** com Google: o navegador padrão abre, você autoriza, a aba mostra “Pronto” e o mimic pede para criar o perfil.
3. **Perfil**: crie com avatar. A área do mimic no Drive é oculta: veja o espaço em *Drive › Configurações › Gerenciar apps › mimic*.
4. **Save**: jogue algo com save detectado, feche o jogo, espere a fila (Mimic Cloud › Histórico).
5. **Segundo PC** (ou outra pasta de instalação em modo portátil): entre na mesma conta → o perfil volta; abra o mesmo jogo → o save vem da nuvem.
6. **Conflito**: desconecte a internet nos dois, jogue nos dois, reconecte → o segundo a sincronizar recebe a tela de conflito.
7. **Revogação**: revogue o acesso em <https://myaccount.google.com/permissions> → o mimic mostra “Entre de novo”, sem perder nada.
8. **Screenshot**: Ctrl+F12 durante o jogo (F12 sozinho é reservado pelo Windows) → aparece na Galeria → com envio automático ligado, aparece no outro PC (Galeria › Atualizar).
9. **Exportar para o Google Drive** (pede `drive.file` à parte) → pasta “mimic Screenshots” visível no Drive.
10. **Excluir dados da nuvem** (com a palavra EXCLUIR) → a área do app fica vazia; os arquivos do PC continuam.
11. Repita num PC **sem** Google Drive para computador instalado.
