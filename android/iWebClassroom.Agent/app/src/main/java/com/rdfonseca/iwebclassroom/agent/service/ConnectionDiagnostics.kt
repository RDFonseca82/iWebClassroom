package com.rdfonseca.iwebclassroom.agent.service

internal object ConnectionDiagnostics {
    fun userMessage(error: Throwable): String {
        val details = generateSequence(error) { it.cause }
            .mapNotNull(Throwable::message)
            .joinToString(" · ")
        return when {
            details.contains("invalid handshake response", ignoreCase = true) ->
                "A ligação em tempo real não foi aceite pelo servidor. O agente vai negociar uma nova sessão automaticamente."
            details.contains("negotiate", ignoreCase = true) ->
                "Não foi possível negociar a ligação em tempo real. Nova tentativa automática em 5 segundos."
            details.contains("handshake", ignoreCase = true) ->
                "Não foi possível concluir a ligação segura em tempo real. Nova tentativa automática em 5 segundos."
            details.contains("401", ignoreCase = true) || details.contains("403", ignoreCase = true) ->
                "O servidor recusou as credenciais deste dispositivo. Remova a configuração e volte a registá-lo."
            details.contains("timeout", ignoreCase = true) || details.contains("timed out", ignoreCase = true) ->
                "O servidor demorou demasiado a responder. A ligação será repetida automaticamente."
            details.isNotBlank() -> details
            else -> "Ligação interrompida. Nova tentativa automática em 5 segundos."
        }
    }
}
