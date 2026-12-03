package com.eflay.gamesavemanager.ui.component

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Menu
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import com.eflay.gamesavemanager.service.ShizukuHelper
import java.io.File
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

private data class PathEntry(val name: String, val directory: Boolean, val count: Int?)

@Composable
fun CustomPathPicker(initialPath: String, folder: Boolean, zip: Boolean, onDismiss: () -> Unit, onSelect: (String) -> Unit) {
    var path by remember { mutableStateOf(initialPath.takeIf { it.startsWith('/') } ?: "/data/data") }
    var directory by remember { mutableStateOf(if (!folder && path != "/data/data") File(path).parent ?: "/" else path) }
    var menu by remember { mutableStateOf(false) }
    var entries by remember { mutableStateOf<List<PathEntry>>(emptyList()) }
    var status by remember { mutableStateOf("") }
    var loading by remember { mutableStateOf(false) }
    fun browse(value: String) { directory = value; path = value }

    LaunchedEffect(directory) {
        loading = true
        entries = emptyList()
        val result = withContext(Dispatchers.IO) { runCatching { readPaths(directory) } }
        entries = result.getOrNull().orEmpty().filter { it.directory || !folder && (!zip || it.name.endsWith(".zip", true)) }
        status = result.exceptionOrNull()?.message ?: "可进入目录，或直接填写完整路径。"
        loading = false
    }
    Dialog(onDismissRequest = onDismiss, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(modifier = Modifier.fillMaxWidth().fillMaxHeight(0.9f).padding(12.dp), shape = MaterialTheme.shapes.large) {
            Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Box {
                        IconButton(onClick = { menu = true }, enabled = !loading) { Icon(Icons.Default.Menu, "快捷位置") }
                        DropdownMenu(expanded = menu, onDismissRequest = { menu = false }) {
                            DropdownMenuItem(text = { Text("内部存储  /storage/emulated/0") }, onClick = { menu = false; browse("/storage/emulated/0") })
                            DropdownMenuItem(text = { Text("根目录  /") }, onClick = { menu = false; browse("/") })
                        }
                    }
                    Text(if (folder) "选择文件夹" else "选择文件", style = MaterialTheme.typography.titleLarge)
                }
                OutlinedTextField(value = path, onValueChange = { path = it }, modifier = Modifier.fillMaxWidth(), label = { Text("路径") }, singleLine = true)
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = { browse(File(directory).parent ?: "/") }, enabled = !loading, modifier = Modifier.weight(1f)) { Text("上一级") }
                    OutlinedButton(onClick = { browse(path.trim()) }, enabled = !loading, modifier = Modifier.weight(1f)) { Text("打开目录") }
                }
                Text(if (loading) "正在读取目录…" else status, style = MaterialTheme.typography.bodySmall)
                LazyColumn(Modifier.weight(1f).fillMaxWidth()) {
                    items(entries, key = { it.name }) { item ->
                        Column(Modifier.fillMaxWidth().clickable {
                            val selected = File(directory, item.name).path
                            if (item.directory) browse(selected) else path = selected
                        }.padding(horizontal = 8.dp, vertical = 10.dp)) {
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                Text(if (item.directory) "📁" else "📄")
                                Spacer(Modifier.width(10.dp))
                                Text(item.name, Modifier.weight(1f), maxLines = 1, overflow = TextOverflow.Ellipsis)
                                if (item.directory) Text(item.count?.let { "$it 项" } ?: "无法读取", style = MaterialTheme.typography.bodySmall)
                            }
                        }
                        HorizontalDivider()
                    }
                }
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = onDismiss, modifier = Modifier.weight(1f)) { Text("取消") }
                    Button(onClick = {
                        val value = path.trim()
                        status = when {
                            !value.startsWith('/') -> "请输入以 / 开头的绝对路径。"
                            zip && !value.endsWith(".zip", true) -> "ZIP 模式请选择或填写 .zip 文件路径。"
                            else -> { onSelect(value); "" }
                        }
                    }, modifier = Modifier.weight(1f)) { Text("使用此路径") }
                }
            }
        }
    }
}

private fun readPaths(path: String): List<PathEntry> {
    if (!path.startsWith('/')) throw IllegalStateException("请输入以 / 开头的绝对路径。")
    val elevated = ShizukuHelper.isAvailable()
    val files = if (ShizukuHelper.isRestrictedPath(path.trimEnd('/') + "/") && elevated) null else File(path).listFiles()
    if (files == null && elevated) {
        val p = ShizukuHelper.escapeShell(path)
        val command = "test -d $p && test -r $p && test -x $p || exit 1; " +
            "for p in $p/* $p/.[!.]* $p/..?*; do [ -e \"\$p\" ] || [ -L \"\$p\" ] || continue; " +
            "if [ -d \"\$p\" ]; then n=-1; if [ -r \"\$p\" ] && [ -x \"\$p\" ]; then n=0; " +
            "for c in \"\$p\"/* \"\$p\"/.[!.]* \"\$p\"/..?*; do [ -e \"\$c\" ] || [ -L \"\$c\" ] || continue; n=\$((n+1)); done; fi; " +
            "printf 'D\\t%s\\t%s\\n' \"\$n\" \"\${p##*/}\"; else printf 'F\\t-1\\t%s\\n' \"\${p##*/}\"; fi; done"
        val result = ShizukuHelper.runShell(command)
        if (!result.success) throw IllegalStateException("无法读取目录；仍可手动填写路径。")
        return result.output.lineSequence().mapNotNull { line ->
            val fields = line.split('\t', limit = 3)
            if (fields.size != 3) null else PathEntry(fields[2], fields[0] == "D", fields[1].toIntOrNull()?.takeIf { it >= 0 })
        }.sortedWith(compareByDescending<PathEntry> { it.directory }.thenBy { it.name.lowercase() }).toList()
    }
    return (files ?: throw IllegalStateException("无法读取目录；仍可手动填写路径，私有目录需要 Shizuku 授权。"))
        .map { PathEntry(it.name, it.isDirectory, if (it.isDirectory) it.list()?.size else null) }
        .sortedWith(compareByDescending<PathEntry> { it.directory }.thenBy { it.name.lowercase() })
}
