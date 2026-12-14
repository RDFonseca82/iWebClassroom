# Publicação Apple através do GitHub num computador Windows

Este guia prepara e publica a mesma aplicação iWebClassroom para iPadOS e macOS sem exigir um
Mac próprio. A compilação, a assinatura e o envio para TestFlight são executados num runner macOS
do GitHub Actions. O servidor continua a ser o servidor local Windows existente.

## 1. O que é necessário

- Uma conta GitHub com acesso de administrador a `RDFonseca82/iWebClassroom`.
- Uma adesão ativa ao Apple Developer Program.
- A função **Account Holder** ou **Admin** na equipa Apple.
- Um iPad físico para testar ReplayKit e a ligação à rede da escola.
- Acesso temporário a um Mac físico ou a um testador com Mac antes da publicação final. O GitHub
  compila a aplicação macOS, mas não consegue validar permissões reais de Screen Recording nem uma
  aula numa rede escolar.

Não instale certificados Apple no Windows e não coloque ficheiros `.p8`, `.p12` ou perfis de
provisionamento no repositório. O workflow usa assinatura automática do Xcode com uma chave de
equipa do App Store Connect.

## 2. Confirmar os identificadores

O projeto está preparado com estes valores:

| Elemento | Identificador |
| --- | --- |
| Aplicação iPadOS e macOS | `app.iwebclassroom.agent` |
| Extensão ReplayKit | `app.iwebclassroom.agent.broadcast` |
| App Group partilhado | `group.app.iwebclassroom.agent` |
| SKU App Store Connect | `IWEBCLASSROOM-APPLE` |
| Apple ID numérico | `6840894875` |

Não altere estes valores depois de publicar uma primeira versão. Se a Apple indicar que o
identificador principal já está ocupado, pare antes de criar os registos e altere os três valores
no `project.yml` e nos entitlements de forma coordenada.

## 3. Registar o App Group

1. No Windows, abra <https://developer.apple.com/account/>.
2. Entre com a conta que pertence à equipa da aplicação.
3. Abra **Certificates, Identifiers & Profiles**.
4. Selecione **Identifiers**.
5. Carregue no botão **+**.
6. Selecione **App Groups** e depois **Continue**.
7. Em descrição, introduza `iWebClassroom Agent Shared Data`.
8. Em Identifier, introduza `group.app.iwebclassroom.agent`.
9. Carregue em **Continue** e depois **Register**.

## 4. Registar a aplicação principal

1. Em **Identifiers**, carregue novamente em **+**.
2. Selecione **App IDs** e **Continue**.
3. Selecione o tipo **App**.
4. Em descrição, introduza `iWebClassroom Agent`.
5. Selecione **Explicit App ID**.
6. Em Bundle ID, introduza `app.iwebclassroom.agent`.
7. Ative a capability **App Groups**.
8. Termine o registo.
9. Abra o identificador que acabou de criar.
10. Na capability **App Groups**, carregue em **Configure**.
11. Selecione `group.app.iwebclassroom.agent`.
12. Confirme com **Continue**, **Assign** e **Save**.

Um App ID explícito pode representar a mesma aplicação em iPadOS e macOS. Não crie um terceiro
Bundle ID para a versão macOS.

## 5. Registar a extensão ReplayKit

1. Em **Identifiers**, carregue em **+** e escolha novamente **App IDs** > **App**.
2. Em descrição, introduza `iWebClassroom Broadcast Extension`.
3. Escolha **Explicit App ID**.
4. Em Bundle ID, introduza `app.iwebclassroom.agent.broadcast`.
5. Ative **App Groups** e conclua o registo.
6. Volte a abrir este identificador.
7. Configure **App Groups** e associe `group.app.iwebclassroom.agent`.
8. Guarde as alterações.

## 6. Obter o Team ID

1. Abra <https://developer.apple.com/account/>.
2. Entre em **Membership details**.
3. Copie o valor **Team ID**.
4. Guarde-o temporariamente num local seguro. Será usado no secret `APPLE_TEAM_ID`.

O Team ID costuma ter dez caracteres e não é o mesmo que o Apple Account, o Key ID ou o Issuer ID.

## 7. Criar a aplicação no App Store Connect

1. Abra <https://appstoreconnect.apple.com/>.
2. Entre em **Apps**.
3. Carregue no botão **+** e escolha **New App**.
4. Selecione as plataformas **iOS** e **macOS**, quando forem apresentadas.
5. Nome: `iWebClassroom`.
6. Idioma principal: **Portuguese (Portugal)**.
7. Bundle ID: selecione `app.iwebclassroom.agent`.
8. SKU: `IWEBCLASSROOM-APPLE`.
9. Crie o registo.

O registo criado tem o Apple ID numérico `6840894875`. Este valor não é secreto e serve para
identificar a aplicação em integrações futuras; a associação dos builds continua a ser feita pelo
Bundle ID `app.iwebclassroom.agent`.

Se o formulário permitir apenas uma plataforma inicialmente, crie o registo iOS com o Bundle ID
indicado e adicione a plataforma macOS dentro da página da aplicação.

## 8. Criar a chave de equipa do App Store Connect

Use uma **Team Key**. Uma Individual Key não possui acesso aos endpoints de provisionamento usados
pela assinatura automática.

1. No App Store Connect, abra **Users and Access**.
2. Abra **Integrations**.
3. Se a API ainda não estiver ativa, o Account Holder deve escolher **Request Access** e aceitar os
   termos.
4. Abra **App Store Connect API** e confirme que está selecionado **Team Keys**.
5. Carregue em **Generate API Key** ou no botão **+**.
6. Nome: `GitHub iWebClassroom Release`.
7. Access: **Admin**.
8. Carregue em **Generate**.
9. Copie o **Issuer ID**.
10. Copie o **Key ID**.
11. Descarregue `AuthKey_<KEY_ID>.p8`.

A chave privada só pode ser descarregada uma vez. Guarde uma cópia cifrada fora do repositório.
Se a perder, revogue-a e crie outra.

## 9. Converter a chave no Windows

Abra PowerShell na raiz do repositório e execute:

```powershell
.\scripts\prepare-app-store-key.ps1 -PrivateKeyPath "C:\Users\SEU_UTILIZADOR\Downloads\AuthKey_XXXXXXXXXX.p8"
```

O script valida a chave, converte-a para Base64 e coloca o resultado na área de transferência. Não
mostra a chave no terminal.

## 10. Criar o ambiente protegido no GitHub

1. Abra <https://github.com/RDFonseca82/iWebClassroom>.
2. Entre em **Settings**.
3. Na barra lateral, abra **Environments**.
4. Carregue em **New environment**.
5. Nome: `apple-production`.
6. Carregue em **Configure environment**.
7. Se o plano GitHub permitir, ative **Required reviewers** e selecione a sua conta.
8. Em **Deployment branches and tags**, limite a execução a branches protegidas ou à branch
   `main`.

O workflow de publicação utiliza este ambiente. A compilação normal não recebe os segredos Apple.

## 11. Criar os quatro secrets

Na página do ambiente `apple-production`, em **Environment secrets**, crie exatamente:

| Nome | Valor |
| --- | --- |
| `APPLE_TEAM_ID` | Team ID copiado no portal Apple |
| `APP_STORE_CONNECT_ISSUER_ID` | Issuer ID da Team Key |
| `APP_STORE_CONNECT_KEY_ID` | Key ID da Team Key |
| `APP_STORE_CONNECT_PRIVATE_KEY_BASE64` | conteúdo que está na área de transferência |

Não acrescente aspas nem espaços antes ou depois dos valores. Nunca use a chave `.p8` como
artefacto e nunca a envie num issue, email ou conversa.

## 12. Executar a validação local no Windows

Na raiz do repositório:

```powershell
.\scripts\validate-apple-project.ps1
dotnet build .\iWebClassroom.slnx --configuration Release --no-restore
```

O primeiro comando valida ficheiros obrigatórios, plists, entitlements e procura segredos Apple
acidentalmente guardados no repositório. Não compila Swift.

## 13. Executar a primeira compilação Apple

1. No GitHub, abra **Actions**.
2. Escolha **Apple build**.
3. Carregue em **Run workflow**.
4. Escolha a branch onde estão os ficheiros Apple.
5. Confirme **Run workflow**.
6. Aguarde pelos jobs **iPadOS** e **macOS**.
7. Abra cada job se existir um erro.
8. Na parte inferior da execução ficam os artefactos `xcresult`, úteis para diagnóstico.

Este workflow não assina nem publica. Pode ser executado antes de configurar a conta Apple.

## 14. Criar os primeiros arquivos assinados sem publicar

1. Abra **Actions** > **Apple TestFlight release**.
2. Escolha **Run workflow**.
3. Version: `0.1.0`.
4. Build number: `1`.
5. Deixe **Upload both platform builds to TestFlight** desativado.
6. Execute e aprove o ambiente `apple-production`, se for solicitado.

O Xcode comunica com o portal Apple, cria ou atualiza os perfis necessários e produz artefactos
assinados. Estes artefactos ficam disponíveis durante 14 dias na execução do GitHub.

## 15. Enviar para TestFlight

Depois de o passo anterior terminar:

1. Volte a executar **Apple TestFlight release**.
2. Use version `0.1.0`.
3. Use um build number novo, por exemplo `2`.
4. Ative **Upload both platform builds to TestFlight**.
5. Execute e aprove o ambiente.
6. Abra o App Store Connect > **iWebClassroom** > **TestFlight**.
7. Aguarde o processamento das duas plataformas.
8. Resolva qualquer pedido de informação sobre export compliance.
9. Adicione utilizadores em **Internal Testing**.

Cada nova execução deve usar um build number maior. A versão só muda quando pretende criar uma
nova versão funcional, por exemplo de `0.1.0` para `0.2.0`.

## 16. Testes obrigatórios antes da App Store

Teste pelo menos:

1. Primeiro registo apontando para `https://IP_DO_SERVIDOR:7443`.
2. Aceitação da permissão de rede local.
3. Perfil de professor atribuído pelo servidor.
4. Perfil de aluno atribuído pelo servidor.
5. Equipamento partilhado, nome do aluno e código de seis algarismos.
6. Aula mista Windows, iPadOS e macOS.
7. Mensagens e blackout.
8. Imagens e vídeos, incluindo validação SHA-256.
9. Partilha do professor para vários destinatários.
10. Visualização e apresentação do ecrã de um aluno.
11. Seleção de monitor no macOS.
12. Interrupção e recuperação do servidor.
13. Mudança entre servidores através de roaming.
14. ReplayKit no iPad com a confirmação do sistema.
15. Screen Recording no macOS.
16. Fechar a janela do macOS, utilizar outra aplicação durante pelo menos dois minutos e confirmar
    no portal que o agente continua online e recebe um comando.
17. Terminar sessão e voltar a entrar no macOS, confirmar o arranque automático e o item na barra
    de menus.
18. No iPad, iniciar ReplayKit, mudar para outra aplicação, interromper temporariamente a rede e
    confirmar a recuperação da transmissão.
19. No iPad, voltar à aplicação sem ReplayKit e confirmar que o agente atualiza a aula e reconecta;
    não é esperado que uma aplicação iPadOS normal permaneça ativa indefinidamente em background.
20. Confirmar que um dispositivo registado não permite editar servidor/NIF e que o desregisto
    confirmado elimina a credencial antes de voltar ao ecrã de configuração.

No firewall da escola, os equipamentos precisam de alcançar o servidor Windows nas portas TCP 7080
e 7443. A porta 7080 serve apenas o bootstrap do certificado; API, consola e SignalR usam HTTPS/WSS
na porta 7443.

## 17. Limitações que devem aparecer na documentação da Store

- No iPad, o início da partilha de ecrã exige confirmação explícita no seletor ReplayKit.
- Sem uma transmissão ReplayKit ativa, o iPadOS pode suspender a aplicação quando outra app fica em
  primeiro plano. O agente reconecta ao regressar; não usa modos de background artificiais.
- O blackout fora da aplicação exige iPad supervisionado e uma política MDM App Lock.
- O iPad só abre aplicações que disponibilizem Universal Links ou URL schemes permitidos.
- O macOS solicita autorização de Screen Recording.
- A aplicação não grava nem envia ecrãs para a cloud; os frames circulam pelo servidor local da
  escola e são mantidos temporariamente em memória.

## 18. Preparar a submissão final

Antes de escolher **Submit for Review**, preencha:

- descrição e palavras-chave em Português, Inglês e Espanhol;
- URL de suporte e URL da política de privacidade;
- classificação etária;
- respostas de App Privacy;
- screenshots de iPad e macOS;
- instruções para a equipa de revisão conseguir testar com um servidor de demonstração;
- contacto de revisão;
- export compliance.

Não envie a aplicação diretamente para revisão antes de TestFlight ter sido testado numa aula real.

## Referências oficiais

- Apple, App IDs: <https://developer.apple.com/help/account/identifiers/register-an-app-id>
- Apple, App Groups: <https://developer.apple.com/help/account/identifiers/enable-app-capabilities/>
- Apple, API keys: <https://developer.apple.com/documentation/appstoreconnectapi/creating-api-keys-for-app-store-connect-api>
- Apple, upload de builds: <https://developer.apple.com/help/app-store-connect/manage-builds/upload-builds/>
- GitHub, environment secrets: <https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments>
- GitHub, runners macOS: <https://docs.github.com/en/actions/reference/runners/github-hosted-runners>
