# Apple 0.1.0 (build 12)

- Adiciona seleção explícita entre Servidor local e iWebIT Cloud no iPadOS e macOS.
- Adiciona registo Cloud por endereço HTTPS público e NIF normalizado no campo existente
  `schoolIdentifier`, mantendo os payloads de plataforma `ipados` e `macos`.
- Mantém o bootstrap e a fixação da CA privada para servidores locais nas portas 7080/7443.
- Usa a confiança TLS pública do sistema para API e SignalR/WebSocket Cloud através de proxies.
- Aplica na Cloud o módulo de licença existente `agents-macos-ipados` e o limite por tenant.
- Migra o token de agente para o Keychain partilhado, com acesso da extensão ReplayKit, sem guardar
  credenciais nas preferências do App Group.
- Adiciona testes de validação do NIF, payloads Local/Cloud, persistência protegida, regressão local e
  cabeçalhos de autorização pós-registo.
