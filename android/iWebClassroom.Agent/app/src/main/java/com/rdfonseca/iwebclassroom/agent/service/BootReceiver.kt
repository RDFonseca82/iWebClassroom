package com.rdfonseca.iwebclassroom.agent.service

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import com.rdfonseca.iwebclassroom.agent.storage.AgentPreferences

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.action == Intent.ACTION_BOOT_COMPLETED && AgentPreferences(context).load() != null) {
            AgentService.start(context)
        }
    }
}
