package com.rdfonseca.iwebclassroom.agent.service

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ConnectionDiagnosticsTest {
    @Test
    fun `cloud uses direct WebSocket`() {
        assertTrue(SignalRConnectionPolicy.usesDirectWebSocket("cloud"))
    }

    @Test
    fun `local keeps SignalR negotiation`() {
        assertFalse(SignalRConnectionPolicy.usesDirectWebSocket("local"))
    }

    @Test
    fun `handshake error has a clear Portuguese message`() {
        val message = ConnectionDiagnostics.userMessage(
            IllegalStateException("An invalid handshake response was received from the server.")
        )
        assertTrue(message.contains("WebSocket direto"))
    }
}
