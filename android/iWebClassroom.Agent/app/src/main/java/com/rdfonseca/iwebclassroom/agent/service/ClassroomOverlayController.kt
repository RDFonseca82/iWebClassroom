package com.rdfonseca.iwebclassroom.agent.service

import android.content.Context
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.PixelFormat
import android.graphics.drawable.GradientDrawable
import android.os.Handler
import android.os.Looper
import android.provider.Settings
import android.view.Gravity
import android.view.View
import android.view.WindowManager
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import com.rdfonseca.iwebclassroom.agent.R

internal class ClassroomOverlayController(private val context: Context) {
    private val main = Handler(Looper.getMainLooper())
    private val windowManager = context.getSystemService(WindowManager::class.java)
    private var currentView: View? = null

    val isAuthorized: Boolean get() = Settings.canDrawOverlays(context)

    fun showBlackout() = main.post {
        if (!isAuthorized) return@post
        val density = context.resources.displayMetrics.density
        val content = LinearLayout(context).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setPadding((32 * density).toInt(), (32 * density).toInt(), (32 * density).toInt(), (32 * density).toInt())
        }
        val logo = ImageView(context).apply {
            setImageResource(R.drawable.iwebclassroom_mark)
            scaleType = ImageView.ScaleType.FIT_CENTER
            background = GradientDrawable().apply {
                setColor(Color.WHITE)
                cornerRadius = 24 * density
            }
            setPadding((10 * density).toInt(), (10 * density).toInt(), (10 * density).toInt(), (10 * density).toInt())
        }
        content.addView(logo, LinearLayout.LayoutParams((150 * density).toInt(), (150 * density).toInt()).apply {
            bottomMargin = (30 * density).toInt()
        })
        content.addView(TextView(context).apply {
            text = "Atenção ao Professor"
            setTextColor(Color.WHITE)
            textSize = 34f
            gravity = Gravity.CENTER
        }, LinearLayout.LayoutParams(WindowManager.LayoutParams.MATCH_PARENT, WindowManager.LayoutParams.WRAP_CONTENT))
        replace(FrameLayout(context).apply {
            setBackgroundColor(Color.rgb(7, 22, 45))
            addView(content, FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.MATCH_PARENT,
                FrameLayout.LayoutParams.MATCH_PARENT
            ))
        })
    }

    fun showFrame(frame: ByteArray) {
        val bitmap = BitmapFactory.decodeByteArray(frame, 0, frame.size) ?: return
        main.post {
            if (!isAuthorized) return@post
            replace(ImageView(context).apply {
                setBackgroundColor(Color.BLACK)
                scaleType = ImageView.ScaleType.FIT_CENTER
                setImageBitmap(bitmap)
            })
        }
    }

    fun hide() = main.post { removeCurrent() }

    private fun replace(view: View) {
        removeCurrent()
        runCatching { windowManager.addView(view, layoutParameters()) }
            .onSuccess { currentView = view }
    }

    private fun removeCurrent() {
        currentView?.let { runCatching { windowManager.removeViewImmediate(it) } }
        currentView = null
    }

    private fun layoutParameters() = WindowManager.LayoutParams(
        WindowManager.LayoutParams.MATCH_PARENT,
        WindowManager.LayoutParams.MATCH_PARENT,
        WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
        WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or
            WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or
            WindowManager.LayoutParams.FLAG_FULLSCREEN,
        PixelFormat.TRANSLUCENT
    ).apply { gravity = Gravity.TOP or Gravity.START }
}
