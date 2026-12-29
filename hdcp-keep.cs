// HDCPを有効にして保持し、DRM動画サイトを開いた時の再認証(暗転)を防ぐ常駐プログラム。終了で解除。
// ビルド: csc /target:winexe /platform:x64 /optimize hdcp-keep.cs
using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

[assembly: System.Reflection.AssemblyTitle("hdcp-keep")]
[assembly: System.Reflection.AssemblyProduct("hdcp-keep")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 AndroPlus")]
[assembly: System.Reflection.AssemblyVersion("1.0.1.0")]

[ComImport, Guid("0A15159D-41C7-4456-93E1-284CD61D4E8D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IOPMVideoOutput {
    void StartInitialization([Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 16)] byte[] random, out IntPtr cert, out int certLen);
    void FinishInitialization([In, MarshalAs(UnmanagedType.LPArray, SizeConst = 256)] byte[] p);
    void GetInformation([In, MarshalAs(UnmanagedType.LPArray, SizeConst = 4112)] byte[] p, [Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 4096)] byte[] info);
    void COPPCompatibleGetInformation(IntPtr p, IntPtr info);
    void Configure([In, MarshalAs(UnmanagedType.LPArray, SizeConst = 4096)] byte[] p, int extraSize, IntPtr extra);
}

public class OpmOutput : IDisposable {
    public void Dispose() { Marshal.FinalReleaseComObject(o); }

    [DllImport("dxva2.dll", PreserveSig = false)]
    static extern void OPMGetVideoOutputsFromHMONITOR(IntPtr mon, int semantics, out int count, out IntPtr outputs);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(long pt, int flags);

    static readonly Guid GetSupported = new Guid("38f2a801-9a6c-48bb-9107-b6696e6f1797");
    static readonly Guid GetVirtual   = new Guid("b2075857-3eda-4d5d-88db-748f8c1a0549");
    static readonly Guid GetActual    = new Guid("1957210a-7766-452a-b99a-d27aed54f03a");
    static readonly Guid SetLevel     = new Guid("9bb9327c-4eb5-4727-9f00-b42b0919c0da");
    const int HDCP = 0x20; // OPM_PROTECTION_TYPE_TYPE_ENFORCEMENT_HDCP

    IOPMVideoOutput o; byte[] key; uint statusSeq, cmdSeq;

    // shortcut: プライマリモニターのみ。複数台で必要になったら EnumDisplayMonitors に変える
    public OpmOutput() {
        int n; IntPtr arr;
        OPMGetVideoOutputsFromHMONITOR(MonitorFromPoint(0, 1), 1, out n, out arr);
        if (n < 1) throw new Exception("OPM output not found");
        o = (IOPMVideoOutput)Marshal.GetObjectForIUnknown(Marshal.ReadIntPtr(arr));
        for (int i = 0; i < n; i++) Marshal.Release(Marshal.ReadIntPtr(arr, i * IntPtr.Size));
        Marshal.FreeCoTaskMem(arr);

        var rnd = new byte[16]; IntPtr pc; int len;
        o.StartInitialization(rnd, out pc, out len);
        var cert = new byte[len]; Marshal.Copy(pc, cert, 0, len); Marshal.FreeCoTaskMem(pc);

        key = Random(16); statusSeq = BitConverter.ToUInt32(Random(4), 0); cmdSeq = BitConverter.ToUInt32(Random(4), 0);
        var init = new byte[40];
        rnd.CopyTo(init, 0); key.CopyTo(init, 16);
        BitConverter.GetBytes(statusSeq).CopyTo(init, 32); BitConverter.GetBytes(cmdSeq).CopyTo(init, 36);
        using (var rsa = LeafKey(cert)) o.FinishInitialization(rsa.Encrypt(init, RSAEncryptionPadding.OaepSHA512));
    }

    static RSA LeafKey(byte[] der) {
        var c = new X509Certificate2Collection();
        c.Import(der);
        foreach (var x in c) {
            bool issuer = false;
            foreach (var y in c) if (!ReferenceEquals(x, y) && y.Issuer == x.Subject) issuer = true;
            if (!issuer) return x.GetRSAPublicKey();
        }
        throw new Exception("leaf certificate not found");
    }

    static byte[] Random(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }

    // AES-CMAC (RFC 4493)
    public static byte[] Cmac(byte[] key, byte[] d, int off) {
        using (var aes = Aes.Create()) {
            aes.Mode = CipherMode.ECB; aes.Padding = PaddingMode.None; aes.Key = key;
            using (var e = aes.CreateEncryptor()) {
                var k = new byte[16]; e.TransformBlock(k, 0, 16, k, 0); Dbl(k);
                int len = d.Length - off, blocks = Math.Max(1, (len + 15) / 16);
                var last = new byte[16]; int tail = len - (blocks - 1) * 16;
                Array.Copy(d, off + (blocks - 1) * 16, last, 0, tail);
                if (tail < 16) { last[tail] = 0x80; Dbl(k); }
                var x = new byte[16];
                for (int b = 0; b < blocks; b++) {
                    for (int i = 0; i < 16; i++) x[i] ^= b == blocks - 1 ? (byte)(last[i] ^ k[i]) : d[off + b * 16 + i];
                    e.TransformBlock(x, 0, 16, x, 0);
                }
                return x;
            }
        }
    }
    static void Dbl(byte[] k) {
        int carry = k[0] >> 7;
        for (int i = 0; i < 15; i++) k[i] = (byte)(k[i] << 1 | k[i + 1] >> 7);
        k[15] = (byte)(k[15] << 1 ^ (carry * 0x87));
    }

    uint Get(Guid what, bool withType) {
        var p = new byte[4112]; var r = Random(16);
        r.CopyTo(p, 16); what.ToByteArray().CopyTo(p, 32);
        BitConverter.GetBytes(statusSeq++).CopyTo(p, 48);
        if (withType) { BitConverter.GetBytes(4).CopyTo(p, 52); BitConverter.GetBytes(HDCP).CopyTo(p, 56); }
        Cmac(key, p, 16).CopyTo(p, 0);
        var info = new byte[4096]; o.GetInformation(p, info);
        var mac = Cmac(key, info, 16);
        for (int i = 0; i < 16; i++) if (mac[i] != info[i] || info[20 + i] != r[i]) throw new Exception("OPM response verification failed");
        Flags = BitConverter.ToUInt32(info, 36);
        return BitConverter.ToUInt32(info, 40);
    }
    public uint Flags;
    public uint Supported() { return Get(GetSupported, false); }
    public uint Virtual() { return Get(GetVirtual, true); }
    public uint Actual() { return Get(GetActual, true); }

    public void SetHdcp(bool on) {
        var p = new byte[4096];
        SetLevel.ToByteArray().CopyTo(p, 16);
        BitConverter.GetBytes(cmdSeq++).CopyTo(p, 32); BitConverter.GetBytes(16).CopyTo(p, 36);
        BitConverter.GetBytes(HDCP).CopyTo(p, 40); BitConverter.GetBytes(on ? 1 : 0).CopyTo(p, 44);
        Cmac(key, p, 16).CopyTo(p, 0);
        o.Configure(p, 0, IntPtr.Zero);
    }
}

static class Program {
    static byte[] Hex(string s) {
        var b = new byte[s.Length / 2];
        for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
        return b;
    }

    static void Main() {
        // RFC 4493 のテストベクター(40バイト)で CMAC を自己検査
        var mac = OpmOutput.Cmac(Hex("2b7e151628aed2a6abf7158809cf4f3c"), Hex("6bc1bee22e409f96e93d7e117393172aae2d8a571e03ac9c9eb76fac45af8e5130c81c46a35ce411"), 0);
        if (BitConverter.ToString(mac) != "DF-A6-67-47-DE-9A-E6-30-30-CA-32-61-14-97-C8-27") throw new Exception("CMAC self-test failed");

        OpmOutput opm = null;
        int fails = 0;
        bool everOn = false;
        while (true) {
            int wait = 5;
            try {
                bool isNew = opm == null;
                if (isNew) opm = new OpmOutput();
                // 他の保持元(ブラウザー等)が異常終了すると virtual=1 のまま実際の HDCP だけ切れるので actual で判定する
                if (isNew || opm.Actual() != 1) {
                    opm.SetHdcp(false); // 要求済みのままだと再度オンにしても無視される
                    opm.SetHdcp(true);
                    System.Threading.Thread.Sleep(2000);
                    if (opm.Actual() == 1) { everOn = true; fails = 0; }
                    else {
                        // Intel iGPU + 32M2V では起動後の2回が認証に失敗し、3回目で出力が作り直され、4回目から成功する。
                        // 間を空けると作業中に暗転するので、すぐに試し切る
                        opm.Dispose(); opm = null;
                        if (++fails < 6) wait = 1;
                        else if (everOn) wait = 600;
                        else return; // 一度も成功しない環境では、暗転を繰り返さないよう終了する
                    }
                }
            } catch { // スリープやモニター切断で出力が破棄されたら取り直す
                if (opm != null) { opm.Dispose(); opm = null; }
            }
            System.Threading.Thread.Sleep(wait * 1000);
        }
    }
}