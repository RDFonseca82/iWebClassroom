package com.rdfonseca.iwebclassroom.agent.network

import com.google.gson.Gson
import com.rdfonseca.iwebclassroom.agent.protocol.ResolveRoomRequest
import com.rdfonseca.iwebclassroom.agent.protocol.ResolveRoomResponse
import com.rdfonseca.iwebclassroom.agent.protocol.RoamingJoinRequest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Test

class SharedRoomContractsTest {
    private val gson = Gson()

    @Test
    fun `room resolution payload uses the existing server contract`() {
        val json = gson.toJson(ResolveRoomRequest("123456", "Joana"))
        val objectValue = gson.fromJson(json, Map::class.java)
        assertEquals("123456", objectValue["code"])
        assertEquals("Joana", objectValue["studentName"])
    }

    @Test
    fun `remote room response and Android handoff decode without a parallel protocol`() {
        val response = gson.fromJson(
            """{"isLocal":false,"roomName":"Matemática","serverUrls":["https://room.example.test"],"handoffToken":"ticket","lesson":null}""",
            ResolveRoomResponse::class.java
        )
        assertFalse(response.isLocal)
        assertEquals("ticket", response.handoffToken)
        assertEquals(listOf("https://room.example.test"), response.serverUrls)
        assertNull(response.lesson)

        val handoff = gson.fromJson(gson.toJson(RoamingJoinRequest("ticket")), Map::class.java)
        assertEquals("ticket", handoff["handoffToken"])
        assertEquals("android", handoff["clientPlatform"])
    }
}
