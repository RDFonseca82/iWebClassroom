package com.rdfonseca.iwebclassroom.agent.service

import org.junit.Assert.assertTrue
import org.junit.Test

class ConnectionDiagnosticsTest {
    @Test
    fun `handshake error has a clear Portuguese message`() {
        val message = ConnectionDiagnostics.userMessage(
            IllegalStateException("An invalid handshake response was received from the server.")
        )
        assertTrue(message.contains("nova sessão automaticamente"))
    }
}
