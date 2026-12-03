package com.eflay.gamesavemanager.service

import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.security.MessageDigest

/** Preserve target-device control bindings in verified NFS MW 2005 PC-format profiles. */
object NfsMwControlRestorePlugin {
    fun matches(name: String) = name.equals("NFS9", ignoreCase = true)
    private const val SIZE = 0xF86C
    private const val START = 0xF4CC
    private const val END = 0xF85C
    private fun md5(b: ByteArray) = MessageDigest.getInstance("MD5").digest(b)
    private fun u32(b: ByteArray, p: Int) = ByteBuffer.wrap(b,p,4).order(ByteOrder.LITTLE_ENDIAN).int
    private fun put(b: ByteArray, p: Int, n: Int) { ByteBuffer.wrap(b,p,4).order(ByteOrder.LITTLE_ENDIAN).putInt(n) }
    private val table = IntArray(256) { i -> var c=i shl 24; repeat(8) { c=if(c<0) (c shl 1) xor 0x04C11DB7 else c shl 1 }; c }
    private fun crc(b: ByteArray, start: Int, end: Int): Int {
        var v=ByteBuffer.wrap(b,start,4).order(ByteOrder.BIG_ENDIAN).int.inv()
        for(i in start+4 until end) v=((v shl 8) or (b[i].toInt() and 255)) xor table[v ushr 24]
        return v.inv()
    }
    private fun validate(b: ByteArray) {
        require(b.size == SIZE && u32(b,4)==SIZE && b.copyOfRange(0x44,0x48).contentEquals("Game".toByteArray()) &&
            md5(b.copyOfRange(0x44,0x4034)).contentEquals(b.copyOfRange(0x34,0x44)) &&
            md5(b.copyOfRange(0x34,SIZE-16)).contentEquals(b.copyOfRange(SIZE-16,SIZE)) &&
            u32(b,0x10)==crc(b,0x1c,0x24) && u32(b,0x14)==crc(b,0x24,SIZE) && u32(b,0x18)==crc(b,0,0x18)) {
            "NFS9 存档格式或校验异常，无法安全保留本机按键，已停止恢复。"
        }
    }
    fun mergeFolder(source: File, target: File, exclude: List<String>) {
        if (!source.isDirectory || !target.isDirectory) return
        source.walkTopDown().filter { it.isFile }.forEach { file ->
            if (!file.name.equals(file.parentFile?.name, ignoreCase=true)) return@forEach
            val relative=file.relativeTo(source).path
            if (SavePathFilter.isExcluded(file.name,relative,exclude)) return@forEach
            val local=File(target,relative)
            if (!local.isFile) return@forEach
            val a=file.readBytes(); val b=local.readBytes(); validate(a); validate(b)
            b.copyInto(a,START,START,END)
            md5(a.copyOfRange(0x34,SIZE-16)).copyInto(a,SIZE-16)
            put(a,0x10,crc(a,0x1c,0x24));put(a,0x14,crc(a,0x24,SIZE));put(a,0x18,crc(a,0,0x18))
            file.writeBytes(a)
        }
    }
}
