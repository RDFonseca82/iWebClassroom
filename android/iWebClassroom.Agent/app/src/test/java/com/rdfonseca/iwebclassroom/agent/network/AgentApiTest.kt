package com.rdfonseca.iwebclassroom.agent.network

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test

class AgentApiTest {
    @Test
    fun `normalizes a valid Portuguese school tax number`() {
        assertEquals("500000000", AgentApi.normalizeSchoolIdentifier("500 000 000"))
    }

    @Test
    fun `rejects invalid school tax number checksum`() {
        assertThrows(IllegalArgumentException::class.java) {
            AgentApi.normalizeSchoolIdentifier("123456780")
        }
    }

    @Test
    fun `cloud URL uses public HTTPS port`() {
        assertEquals(
            "https://escola.iwebclassroom.app:443",
            AgentApi.normalizeServerUrl("escola.iwebclassroom.app", true)
        )
    }
}
