package com.rdfonseca.iwebclassroom.agent.service

internal object SignalRConnectionPolicy {
    fun usesDirectWebSocket(connectionMode: String): Boolean =
        connectionMode.equals("cloud", ignoreCase = true)
}

internal object ConnectionDiagnostics {
    fun userMessage(error: Throwable): String {
        val details = generateSequence(error) { it.cause }
            .mapNotNull(Throwable::message)
            .joinToString(" · ")
        return when {
            details.contains("invalid handshake response", ignoreCase = true) ->
                "O proxy Cloud não concluiu a ligação em tempo real. O agente vai tentar novamente por WebSocket direto."
            details.contains("handshake", ignoreCase = true) ->
                "Não foi possível concluir a ligação segura em tempo real ao servidor. Nova tentativa automática em 5 segundos."
            details.contains("401", ignoreCase = true) || details.contains("403", ignoreCase = true) ->
                "O servidor recusou as credenciais deste dispositivo. Remova a configuração e volte a registá-lo."
            details.contains("timeout", ignoreCase = true) || details.contains("timed out", ignoreCase = true) ->
                "O servidor demorou demasiado a responder. A ligação será repetida automaticamente."
            details.isNotBlank() -> details
            else -> "Ligação interrompida. Nova tentativa automática em 5 segundos."
        }
    }
}
