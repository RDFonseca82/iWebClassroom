package com.rdfonseca.iwebclassroom.agent.network

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class SignalRRecordsTest {
    @Test
    fun `splits handshake and invocation in one websocket message`() {
        val records = SignalRRecords.split("{}\u001e{\"type\":6}\u001e")
        assertEquals(listOf("{}", "{\"type\":6}"), records)
    }

    @Test
    fun `accepts empty successful handshake`() {
        assertNull(SignalRRecords.handshakeError("{}"))
    }

    @Test
    fun `returns server handshake error`() {
        assertEquals("unauthorized", SignalRRecords.handshakeError("{\"error\":\"unauthorized\"}"))
    }
}
