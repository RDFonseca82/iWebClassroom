## Novidades

- Windows: novos ícones em dez resoluções para o agente e o servidor local. O atalho iWebClassroom Server abre a administração local.

- No iPadOS, a saída da aplicação deixa de revogar o espelhamento enquanto a extensão ReplayKit mantém a segunda ligação do dispositivo; o pedido de autorização também deixa de reaparecer quando a transmissão já está ativa.
- Android e iPadOS passam a manter a identidade da aula temporária em salas partilhadas, incluindo durante reconexões e quando o aluno muda para outra aplicação; o Android apresenta agora o formulário de nome e código quando o portal atribui o dispositivo a uma zona partilhada.
- No Android, o serviço em primeiro plano aplica bloqueio e espelhamento através de uma sobreposição autorizada e mantém a captura depois da confirmação do sistema. O ecrã bloqueado apresenta o logótipo iWebClassroom e **Atenção ao Professor**.
- No iPadOS, a extensão ReplayKit recebe comandos e o ecrã do professor enquanto outra aplicação está ativa, guarda a apresentação e notifica o aluno; ao regressar ao iWebClassroom, o estado aparece imediatamente. O bloqueio sobre outras aplicações continua reservado pelo iPadOS a dispositivos supervisionados/MDM.
- O modo aula do iPadOS passa a entregar a ligação à extensão ReplayKit: depois da confirmação obrigatória do sistema no início da aula, o iPad mantém heartbeat, recebe comandos e continua online enquanto o aluno trabalha noutras aplicações; o ecrã só é enviado quando o professor pede.
- iPadOS e macOS apresentam agora uma área de ficheiros da aula, com receção das fichas do professor, gravação/partilha através do seletor do sistema e envio de trabalhos dos alunos pelo contrato existente.
- As permissões suportadas são pedidas depois do registo: notificações em ambas as plataformas e captura de ecrã no macOS. A autorização ReplayKit continua a exigir confirmação explícita do iPadOS em cada transmissão.
- O agente Android substitui o cliente SignalR Java incompatível com o proxy Cloud por negociação e WebSocket autenticados explícitos, com confirmação do handshake e heartbeat SignalR, mantendo o serviço ligado quando o aluno usa outras aplicações.
- Os ícones Windows, Android, iPadOS e macOS foram regenerados com a marca oficial a ocupar uma área maior; os atalhos Windows passam a usar alvo, índice e recurso de ícone explícitos.
- A configuração iPadOS é apresentada sempre no esquema claro institucional, com campos e texto de elevado contraste.
- Os agentes Apple passam a apresentar um dashboard próprio depois do registo: a configuração do servidor fica bloqueada, a aula ativa mostra professor, sala/turma, aluno e hora prevista de fim, e o único caminho para voltar à configuração é **Desregistar este dispositivo** com confirmação.
- O agente macOS mantém a ligação quando a janela é fechada ou fica em segundo plano, disponibiliza o estado na barra de menus e regista-se como aplicação de arranque no login através da API oficial `SMAppService`.
- A extensão ReplayKit do iPadOS mantém o canal autenticado enquanto a transmissão está ativa, envia heartbeat e recupera automaticamente de quebras de rede. Fora de uma transmissão ReplayKit, o iPadOS pode suspender a aplicação e esta reconecta ao regressar ao primeiro plano.
- iPadOS e macOS usam agora a marca e os AppIcon institucionais mais recentes, alinhados com os agentes Windows e Android.
- Os dispositivos registados numa escola Cloud ficam agora **Pendentes de aprovação**. Só o administrador dessa mesma escola pode aprovar ou revogar o acesso; enquanto aguardam, não abrem o canal SignalR nem recebem comandos de aula.
- O agente Android passa a usar WebSocket direto no modo Cloud, evitando falhas de negociação através de proxies, e apresenta o estado pendente em português em vez de um erro técnico de handshake.
- A aplicação Android adota a identidade visual institucional do site e do agente Windows, com azul-marinho, azul, verde-menta e a marca oficial iWebClassroom.
- O agente Android pode agora escolher entre um servidor local e um servidor iWebIT Cloud. No modo Cloud introduz o endereço público e o NIF da escola, usa HTTPS público na porta 443 e fica associado ao tenant correto na consola central.
- O servidor Cloud valida o NIF, o módulo **Agentes Android** e o limite de dispositivos antes de criar a credencial; os pedidos autenticados seguintes mantêm o isolamento pelo UUID da escola.
- Primeira versão do agente nativo para tablets Android e Chromebooks, ligada ao mesmo servidor e compatível com aulas mistas Windows, Apple e Android.
- O agente Android inclui inscrição segura, certificado HTTPS da escola importado, credenciais protegidas pelo Android Keystore, serviço persistente, mensagens, blackout, receção do ecrã do professor e acesso ao painel do professor.
- O APK Android é assinado com uma chave permanente e publicado na mesma release GitHub dos instaladores Windows.
- O portal só apresenta e autoriza o download do APK às escolas cuja licença tenha o módulo **agents-android** ativo.
- Novo perfil de licenciamento Cloud, limitado inicialmente a 60 computadores e com preço sob consulta no processo comercial.
- O mesmo servidor passa a ser compilado como Servidor Local e Cloud Node, com serviços, pastas de dados, `UpgradeCode` e modos de licenciamento separados.
- A pipeline compila e valida o MSI privado `iWebClassroom-CloudNode`, mas não o publica na release pública nem nas transferências das escolas.
- A licença sincronizada identifica `deployment_mode`; instalações locais recusam licenças Cloud e o Cloud Node recusa licenças locais.
- Consolidada a infraestrutura dos agentes macOS/iPadOS e Android, com identificação da plataforma e módulos anuais opcionais de licenciamento.
- O servidor local bloqueia agentes Apple ou Android sem o módulo ativo e devolve uma mensagem traduzida que identifica o módulo necessário; a última licença sincronizada continua válida offline.
- O inventário enviado à Cloud passa a incluir a plataforma do dispositivo e foi acrescentado o SQL Server para catálogo, propostas e ativação dos módulos por escola.
- Os alunos podem enviar documentos PDF ou Office ao professor; a consola apresenta um aviso, identifica o aluno e permite descarregar ou apagar cada entrega.
- Novos documentos do professor geram uma notificação no Windows e abrem automaticamente o agente do aluno na área da aula.
- Depois de uma instalação ou atualização, o agente volta a arrancar automaticamente na sessão do utilizador, sem exigir reinício do computador.
- Corrigida a publicação das miniaturas dos ecrãs dos alunos, incluindo computadores de salas fixas e turmas com muitos agentes no mesmo endereço de rede.
- Os agentes dos alunos em salas fixas passam a apresentar a aula ativa, professor, e-mail, nome do aluno e hora prevista de fim.
- O professor pode disponibilizar e apagar documentos PDF, Word, Excel e PowerPoint até 100 MB durante a aula; cada aluno escolhe onde guardar o ficheiro no seu computador.
- A administração local apresenta, em tempo real, CPU, RAM, memória do processo, agentes online, aulas ativas, threads e tempo de atividade do servidor.
- Os manifestos e a release do GitHub incluem este resumo para a página **Transferências** da gestão cloud.

## Correções técnicas

- Na primeira execução após a atualização, as credenciais Apple dos builds anteriores são migradas
  automaticamente do Keychain privado da app para o grupo partilhado com a extensão ReplayKit,
  preservando o registo e a aprovação existentes do iPad.
- A pipeline Apple passa a substituir `KeychainAccessGroup` pelo Team ID real no `Info.plist` da
  app iPadOS e da extensão ReplayKit antes da assinatura. Assim, ambas leem a mesma credencial
  protegida e a transmissão deixa de terminar com a indicação incorreta de servidor desligado.
- O botão ReplayKit do iPadOS deixa de ficar invisível sobre o fundo claro: o controlo oficial do
  sistema surge agora como um botão azul de gravação, com instrução explícita para confirmar
  **Iniciar transmissão**, e desaparece quando o heartbeat da extensão confirma o modo aula ativo.
- As credenciais temporárias de roaming Apple ficam num item Keychain separado, partilhado apenas com a extensão ReplayKit; uma revisão de sessão força a extensão a trocar de servidor sem expor o token nas preferências App Group.
- O agente Android implementa o contrato existente `/api/v1/rooms/resolve` e `/api/v1/rooms/roam`, guarda a sessão temporária cifrada e regressa ao registo permanente quando a aula termina.
- A extensão ReplayKit recebe diretamente `ReceiveCommand`, `LessonEnded` e `DocumentsChanged`, mantém presença sem enviar imagens quando não existem visualizadores e atualiza os destinatários quando o professor inicia ou termina a observação.
- O agente Apple passa a consumir os endpoints autenticados de documentos da aula e preserva o isolamento por aula, agente e escola já imposto pelo servidor.
- O cliente Apple passou a consumir o contrato existente `/api/v1/agent/lesson`, a reagir ao evento SignalR `LessonEnded` e a enviar mensagens ping do protocolo SignalR para manter a sessão ativa.
- O desregisto Apple elimina a credencial do Keychain, certificados locais, configuração Cloud/NIF e estado ReplayKit, preservando apenas a identidade física do equipamento para um registo posterior.
- O inventário do nó Cloud é sincronizado por `SchoolId`, preservando o isolamento entre escolas e separando aprovação administrativa de atribuição a sala.
- O NIF é normalizado e validado pelo dígito de controlo antes do registo; deixa de ficar guardado nas preferências do Android depois de emitida a credencial.
- O endpoint de versão e o `health check` identificam agora o perfil de produto e o modo de alojamento em execução.
- A captura das miniaturas passou a ser executada no contexto gráfico correto do Windows.
- A consulta do estado da aula e restantes pedidos recorrentes usam limites independentes por agente, evitando bloqueios HTTP 429 em escolas com muitos computadores.
- Os documentos da aula sobrevivem a um reinício do serviço local e são eliminados automaticamente quando a aula termina.
