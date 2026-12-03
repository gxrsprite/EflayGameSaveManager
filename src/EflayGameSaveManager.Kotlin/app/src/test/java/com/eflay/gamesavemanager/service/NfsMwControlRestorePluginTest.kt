package com.eflay.gamesavemanager.service
import org.junit.Assert.*
import org.junit.Test
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.file.Files
import java.security.MessageDigest
class NfsMwControlRestorePluginTest {
 private fun put(b:ByteArray,p:Int,v:Int){ByteBuffer.wrap(b,p,4).order(ByteOrder.LITTLE_ENDIAN).putInt(v)}
 private fun md5(b:ByteArray)=MessageDigest.getInstance("MD5").digest(b)
 private fun crc(b:ByteArray,s:Int,e:Int):Int {var v=ByteBuffer.wrap(b,s,4).order(ByteOrder.BIG_ENDIAN).int.inv();for(i in s+4 until e){var t=(v ushr 24) shl 24;repeat(8){t=if(t<0)(t shl 1) xor 0x04C11DB7 else t shl 1};v=((v shl 8) or (b[i].toInt() and 255)) xor t};return v.inv()}
 private fun save(progress:Byte,control:Byte):ByteArray {val b=ByteArray(0xF86C);put(b,4,b.size);"Game".toByteArray().copyInto(b,0x44);b[0x5000]=progress;b.fill(control,0xf4cc,0xf85c);md5(b.copyOfRange(0x44,0x4034)).copyInto(b,0x34);md5(b.copyOfRange(0x34,b.size-16)).copyInto(b,b.size-16);put(b,0x10,crc(b,0x1c,0x24));put(b,0x14,crc(b,0x24,b.size));put(b,0x18,crc(b,0,0x18));return b}
 @Test fun mergeKeepsLocalControlsAndRemoteProgress(){val root=Files.createTempDirectory("nfs-controls").toFile();try{val src=root.resolve("source/Victor/Victor");src.parentFile!!.mkdirs();src.writeBytes(save(22,31));val dst=root.resolve("target/Victor/Victor");dst.parentFile!!.mkdirs();dst.writeBytes(save(88,57));NfsMwControlRestorePlugin.mergeFolder(root.resolve("source"),root.resolve("target"),emptyList());val r=src.readBytes();assertEquals(22,r[0x5000].toInt());assertTrue(r.copyOfRange(0xf4cc,0xf85c).all{it==57.toByte()});assertArrayEquals(md5(r.copyOfRange(0x34,r.size-16)),r.copyOfRange(r.size-16,r.size))}finally{root.deleteRecursively()}}
 @Test fun corruptLocalStopsBeforeChanges(){val root=Files.createTempDirectory("nfs-controls").toFile();try{val src=root.resolve("source/Victor/Victor");src.parentFile!!.mkdirs();val original=save(22,31);src.writeBytes(original);val dst=root.resolve("target/Victor/Victor");dst.parentFile!!.mkdirs();val bad=save(88,57);bad[0x5000]=0;dst.writeBytes(bad);try{NfsMwControlRestorePlugin.mergeFolder(root.resolve("source"),root.resolve("target"),emptyList());fail("expected failure")}catch(_:IllegalArgumentException){};assertArrayEquals(original,src.readBytes())}finally{root.deleteRecursively()}}
}
