// =====================================================================
//  패치 방식 (exe 안에 넣은 patch.zip을 사용)
//
//  1) 파일 덮어쓰기: patch/ 폴더의 파일을 게임 폴더 같은 위치에 복사
//  2) 명령 파일 patch/kjpatch.txt (있을 때만): 원본 파일 없이 고치는 방법
//     공개 배포(깃허브)에는 게임 원본/수정 파일을 넣으면 안 되므로 이 방식을 쓴다.
//       BYTES  |파일|원본MD5|결과MD5|설명|오프셋:원래>새값 ...   (16진수, 공백으로 구분)
//       REPLACE|파일|원본MD5|kjdata/파일|설명                  (원본이 맞을 때만 통째로 교체)
//       SPLICE |파일|원본MD5|결과MD5|kjdata/파일.kjs|설명       (원본의 지정 위치에 번역 문자열만 끼워 넣음)
//       KVADD  |파일|토큰|값                                    (Source 엔진 UTF-16 문구 파일에 없는 줄만 추가)
//       LEGACY |폴더|지울파일;지울파일                          (예전 bat 패치 백업 폴더가 있으면 먼저 되돌림)
//     줄 맨 앞이 #이면 주석. kjpatch.txt와 kjdata/ 폴더는 게임 폴더에 복사되지 않는다.
//
//  - 원본은 "파일.kjbak"으로 백업, 새로 생기는 파일은 기록해 두었다가 복원 때 삭제
//  - 게임 폴더에 설치 기록(GameConfig.RecordFile)을 남겨 적용 여부·버전을 판단
//  코드 자체를 고쳐야 하는 패치는 examples/oxenfree/OxenfreePatcher.cs 참고
// =====================================================================
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

static class Patcher
{
    public static string Version { get { return GameConfig.Version; } }
    public static Action<string> Log = s => { };
    const string BackupExt = ".kjbak";
    const string Manifest = "kjpatch.txt";
    const string DataDir = "kjdata/";

    // ---------------------------------------------------------------- 게임 폴더 찾기
    public static bool IsGameDir(string d)
    {
        try { return !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, GameConfig.CheckFile)); } catch { return false; }
    }

    public static string FindGameDir(string hint)
    {
        var cands = new List<string>();
        if (!string.IsNullOrEmpty(hint)) cands.Add(hint);
        cands.Add(AppDomain.CurrentDomain.BaseDirectory);
        cands.Add(Directory.GetCurrentDirectory());
        foreach (var c0 in cands)
        {
            try
            {
                var c = Path.GetFullPath(c0);
                for (int i = 0; i < 4 && c != null; i++)
                {
                    if (IsGameDir(c)) return c;
                    c = Path.GetDirectoryName(c);
                }
            }
            catch { }
        }
        foreach (var lib in SteamLibraries())
        {
            var d = Path.Combine(lib, "steamapps", "common", GameConfig.SteamFolder);
            if (IsGameDir(d)) return d;
        }
        return null;
    }

    static IEnumerable<string> SteamLibraries()
    {
        var roots = new List<string>();
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                if (k != null && k.GetValue("SteamPath") != null) roots.Add(k.GetValue("SteamPath").ToString().Replace('/', '\\'));
        }
        catch { }
        try
        {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                if (k != null && k.GetValue("InstallPath") != null) roots.Add(k.GetValue("InstallPath").ToString());
        }
        catch { }
        var libs = new List<string>(roots);
        foreach (var r in roots)
        {
            try
            {
                var vdf = Path.Combine(r, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\""))
                    libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch { }
        }
        return libs.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsGameRunning()
    {
        try { return System.Diagnostics.Process.GetProcessesByName(GameConfig.ProcessName).Length > 0; } catch { return false; }
    }

    // ---------------------------------------------------------------- 설치 기록
    // 1줄: 버전, 그다음 줄: "B|상대경로"(백업한 원본) 또는 "N|상대경로"(새로 생긴 파일)
    static string RecordPath(string gameDir) { return Path.Combine(gameDir, GameConfig.RecordFile); }

    static string InstalledVersion(string gameDir)
    {
        try { var p = RecordPath(gameDir); return File.Exists(p) ? File.ReadAllLines(p).FirstOrDefault() : null; } catch { return null; }
    }

    public static bool IsPatched(string gameDir) { return InstalledVersion(gameDir) != null; }
    public static bool NeedsUpdate(string gameDir) { var v = InstalledVersion(gameDir); return v != null && v.Trim() != Version; }

    static ZipArchive OpenPatch()
    {
        var st = typeof(Patcher).Assembly.GetManifestResourceStream("patch.zip");
        if (st == null) throw new Exception("패치 파일(patch.zip)이 설치기에 들어 있지 않습니다.");
        return new ZipArchive(st, ZipArchiveMode.Read);
    }

    static string Rel(string p) { return p.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar); }

    internal static string Md5(string path)
    {
        using (var md5 = System.Security.Cryptography.MD5.Create())
        using (var fs = File.OpenRead(path))
            return BitConverter.ToString(md5.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
    }

    internal static string Md5(byte[] data)
    {
        using (var md5 = System.Security.Cryptography.MD5.Create())
            return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    static byte[] ReadEntry(ZipArchiveEntry e)
    {
        using (var s = e.Open())
        using (var ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
    }

    // 원본을 한 번만 백업하고 기록에 남김
    internal static void Backup(string gameDir, string rel, List<string> record)
    {
        var dst = Path.Combine(gameDir, rel);
        var line = "B|" + rel;
        if (record.Contains(line)) return;
        var bak = dst + BackupExt;
        if (!File.Exists(bak)) File.Copy(dst, bak);
        record.Add(line);
    }

    // ---------------------------------------------------------------- 설치
    public static bool Install(string gameDir)
    {
        if (IsGameRunning()) { Log("! 게임이 실행 중입니다. 게임을 끄고 다시 시도하세요."); return false; }
        if (IsPatched(gameDir))
        {
            Log("이전 패치를 먼저 되돌립니다...");
            if (!Restore(gameDir)) return false;
        }

        var record = new List<string> { Version };
        int count = 0, skipped = 0;
        using (var zip = OpenPatch())
        {
            var man = zip.GetEntry(Manifest);
            var cmds = new List<string[]>();
            if (man != null)
                foreach (var raw in Encoding.UTF8.GetString(ReadEntry(man)).Split(new[] { '\n' }))
                {
                    var l = raw.Trim().TrimStart('\uFEFF');
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    cmds.Add(l.Split(new[] { '|' }).Select(x => x.Trim()).ToArray());
                }

            // 예전 bat 패치 백업 폴더가 있으면 먼저 원래대로
            foreach (var c in cmds.Where(c => c[0] == "LEGACY")) Legacy(gameDir, c);

            // 1) 그냥 복사하는 파일
            var files = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name) && e.FullName != Manifest && !e.FullName.StartsWith(DataDir)).ToList();
            foreach (var e in files)
            {
                var rel = Rel(e.FullName);
                var dst = Path.Combine(gameDir, rel);
                var dir = Path.GetDirectoryName(dst);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(dst)) Backup(gameDir, rel, record);
                else record.Add("N|" + rel);
                using (var src = e.Open())
                using (var fs = File.Create(dst)) src.CopyTo(fs);
                count++;
            }
            if (files.Count > 0) Log("파일 " + files.Count + "개 복사");

            // 2) 명령 파일
            foreach (var c in cmds)
            {
                bool? r = null;
                try
                {
                    if (c[0] == "BYTES") r = DoBytes(gameDir, c, record);
                    else if (c[0] == "REPLACE") r = DoReplace(gameDir, c, zip, record);
                    else if (c[0] == "KVADD") r = DoKvAdd(gameDir, c, record);
                    else if (c[0] == "SPLICE") r = DoSplice(gameDir, c, zip, record);
                    else if (c[0] == "XNBRECT") r = DoXnbRect(gameDir, c, zip, record);
                    else if (c[0] == "SOLCODE") r = SolCode.Apply(gameDir, c, record);
                }
                catch (Exception ex) { Log("! " + c[1] + ": " + ex.Message); r = false; }
                if (r == true) count++;
                else if (r == false) skipped++;
            }
            FlushKv(gameDir, record, ref count);
        }
        File.WriteAllLines(RecordPath(gameDir), record);
        Log(count + "건 적용, 원본은 " + BackupExt + "로 백업");
        if (skipped > 0) Log("! " + skipped + "건은 게임 파일 버전이 달라 건너뛰었습니다.");
        return true;
    }

    // BYTES|파일|원본MD5|결과MD5|설명|오프셋:원래>새값 ...
    static bool? DoBytes(string gameDir, string[] c, List<string> record)
    {
        var rel = Rel(c[1]); var path = Path.Combine(gameDir, rel);
        if (!File.Exists(path)) { Log("! " + c[1] + " 없음 → 건너뜀"); return false; }
        var h = Md5(path);
        if (h == c[3]) { Log("이미 적용: " + c[4]); return null; }
        if (h != c[2]) { Log("! 버전이 달라 건너뜀: " + c[4]); return false; }
        var b = File.ReadAllBytes(path);
        foreach (var e in c[5].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var a = e.Split(new[] { ':', '>' });
            int off = Convert.ToInt32(a[0], 16);
            byte o = Convert.ToByte(a[1], 16), n = Convert.ToByte(a[2], 16);
            if (b[off] != o) throw new Exception(string.Format("0x{0:X} 바이트가 예상과 다름", off));
            b[off] = n;
        }
        if (Md5(b) != c[3]) throw new Exception("고친 결과 확인 실패");
        Backup(gameDir, rel, record);
        File.WriteAllBytes(path, b);
        Log("적용: " + c[4]);
        return true;
    }

    // REPLACE|파일|원본MD5|kjdata/파일|설명
    static bool? DoReplace(string gameDir, string[] c, ZipArchive zip, List<string> record)
    {
        var rel = Rel(c[1]); var path = Path.Combine(gameDir, rel);
        var e = zip.GetEntry(c[3]);
        if (e == null) throw new Exception("설치기 안에 " + c[3] + " 없음");
        var data = ReadEntry(e);
        if (!File.Exists(path)) { Log("! " + c[1] + " 없음 (기존 한글화가 먼저 깔려 있어야 함) → 건너뜀"); return false; }
        var h = Md5(path);
        if (h == Md5(data)) { Log("이미 적용: " + c[4]); return null; }
        if (h != c[2]) { Log("! 버전이 달라 건너뜀: " + c[4]); return false; }
        Backup(gameDir, rel, record);
        File.WriteAllBytes(path, data);
        Log("적용: " + c[4]);
        return true;
    }

    // SPLICE|파일|원본MD5|결과MD5|kjdata/파일.kjs|설명
    //   .kjs 한 줄 = 바이트위치|원래길이|새 문자열(UTF-8, JSON 문자열 그대로). 원본 문구는 들어 있지 않음
    static bool? DoSplice(string gameDir, string[] c, ZipArchive zip, List<string> record)
    {
        var rel = Rel(c[1]); var path = Path.Combine(gameDir, rel);
        if (!File.Exists(path)) { Log("! " + c[1] + " 없음 → 건너뜀"); return false; }
        var h = Md5(path);
        if (h == c[3]) { Log("이미 적용: " + c[5]); return null; }
        if (h != c[2]) { Log("! 버전이 달라 건너뜀: " + c[5]); return false; }
        var e = zip.GetEntry(c[4]);
        if (e == null) throw new Exception("설치기 안에 " + c[4] + " 없음");
        var edits = new List<KeyValuePair<long, KeyValuePair<int, byte[]>>>();
        foreach (var line in Encoding.UTF8.GetString(ReadEntry(e)).Split(new[] { '\n' }))
        {
            if (line.Length == 0) continue;
            int a = line.IndexOf('|'), b = line.IndexOf('|', a + 1);
            edits.Add(new KeyValuePair<long, KeyValuePair<int, byte[]>>(long.Parse(line.Substring(0, a)),
                new KeyValuePair<int, byte[]>(int.Parse(line.Substring(a + 1, b - a - 1)), Encoding.UTF8.GetBytes(line.Substring(b + 1)))));
        }
        var src = File.ReadAllBytes(path);
        var ms = new MemoryStream(src.Length + src.Length / 2);
        long pos = 0;
        foreach (var ed in edits.OrderBy(x => x.Key))
        {
            if (ed.Key < pos || ed.Key + ed.Value.Key > src.Length) throw new Exception("끼워 넣을 위치가 잘못됨");
            ms.Write(src, (int)pos, (int)(ed.Key - pos));
            ms.Write(ed.Value.Value, 0, ed.Value.Value.Length);
            pos = ed.Key + ed.Value.Key;
        }
        ms.Write(src, (int)pos, (int)(src.Length - pos));
        var outb = ms.ToArray();
        if (Md5(outb) != c[3]) throw new Exception("결과 확인값이 맞지 않음");
        Backup(gameDir, rel, record);
        File.WriteAllBytes(path, outb);
        Log("적용: " + c[5]);
        return true;
    }


    // XNBRECT|파일|원본MD5|결과MD5|kjdata/파일.kjimg|설명
    //   XNB 텍스처(LZ4 압축 가능)를 풀어 지정한 사각형 픽셀만 바꾼 뒤 비압축 XNB로 저장. .kjimg에는 바꿀 사각형 픽셀만 들어 있음
    static bool? DoXnbRect(string gameDir, string[] c, ZipArchive zip, List<string> record)
    {
        var rel = Rel(c[1]); var path = Path.Combine(gameDir, rel);
        if (!File.Exists(path)) { Log("! " + c[1] + " 없음 → 건너뜀"); return false; }
        var h = Md5(path);
        if (h == c[3]) { Log("이미 적용: " + c[5]); return null; }
        if (h != c[2]) { Log("! 버전이 달라 건너뜀: " + c[5]); return false; }
        var e = zip.GetEntry(c[4]);
        if (e == null) throw new Exception("설치기 안에 " + c[4] + " 없음");
        var src = File.ReadAllBytes(path);
        byte[] body;
        if ((src[5] & 0x40) != 0)
        {
            int dsz = BitConverter.ToInt32(src, 10);
            body = Lz4Block(src, 14, src.Length - 14, dsz);
        }
        else { body = new byte[src.Length - 10]; Buffer.BlockCopy(src, 10, body, 0, body.Length); }
        var p = ReadEntry(e);
        int off = BitConverter.ToInt32(p, 0), n = BitConverter.ToInt32(p, 4), q = 8;
        int texW = BitConverter.ToInt32(body, off - 16);
        for (int k = 0; k < n; k++)
        {
            int x = BitConverter.ToInt32(p, q), y = BitConverter.ToInt32(p, q + 4), w = BitConverter.ToInt32(p, q + 8), hh = BitConverter.ToInt32(p, q + 12); q += 16;
            for (int r = 0; r < hh; r++) { Buffer.BlockCopy(p, q, body, off + ((y + r) * texW + x) * 4, w * 4); q += w * 4; }
        }
        var outb = new byte[10 + body.Length];
        Buffer.BlockCopy(src, 0, outb, 0, 5); outb[5] = (byte)(src[5] & 0x01);
        BitConverter.GetBytes(outb.Length).CopyTo(outb, 6);
        Buffer.BlockCopy(body, 0, outb, 10, body.Length);
        if (Md5(outb) != c[3]) throw new Exception("결과 확인값이 맞지 않음");
        Backup(gameDir, rel, record);
        File.WriteAllBytes(path, outb);
        Log("적용: " + c[5]);
        return true;
    }

    static byte[] Lz4Block(byte[] s, int i, int len, int dsz)
    {
        var d = new byte[dsz]; int o = 0, end = i + len;
        while (i < end)
        {
            int tok = s[i++], lit = tok >> 4;
            if (lit == 15) { int b; do { b = s[i++]; lit += b; } while (b == 255); }
            Buffer.BlockCopy(s, i, d, o, lit); i += lit; o += lit;
            if (i >= end) break;
            int ofs = s[i] | (s[i + 1] << 8); i += 2;
            int ml = tok & 15;
            if (ml == 15) { int b; do { b = s[i++]; ml += b; } while (b == 255); }
            ml += 4;
            for (int k = 0; k < ml; k++) { d[o] = d[o - ofs]; o++; }
        }
        if (o != dsz) throw new Exception("압축 해제 크기가 맞지 않음");
        return d;
    }

    // KVADD|파일|토큰|값 — 같은 파일 줄을 모아 두었다가 한 번에 씀
    static readonly Dictionary<string, List<KeyValuePair<string, string>>> kvPending = new Dictionary<string, List<KeyValuePair<string, string>>>();
    static bool? DoKvAdd(string gameDir, string[] c, List<string> record)
    {
        var rel = Rel(c[1]);
        if (!kvPending.ContainsKey(rel)) kvPending[rel] = new List<KeyValuePair<string, string>>();
        kvPending[rel].Add(new KeyValuePair<string, string>(c[2], c.Length > 3 ? c[3] : ""));
        return null;
    }

    static void FlushKv(string gameDir, List<string> record, ref int count)
    {
        foreach (var kv in kvPending)
        {
            var path = Path.Combine(gameDir, kv.Key);
            if (!File.Exists(path)) continue;
            var b = File.ReadAllBytes(path);
            if (b.Length < 2 || b[0] != 0xFF || b[1] != 0xFE) { Log("! " + kv.Key + ": UTF-16 파일이 아니라 건너뜀"); continue; }
            var text = Encoding.Unicode.GetString(b, 2, b.Length - 2);
            var add = new StringBuilder();
            foreach (var t in kv.Value)
                if (text.IndexOf("\"" + t.Key + "\"", StringComparison.OrdinalIgnoreCase) < 0)
                    add.Append("\r\n        //# " + t.Key + " (보완)\r\n        \"" + t.Key + "\" \"" + t.Value + "\"\r\n");
            if (add.Length == 0) continue;
            int last = text.LastIndexOf('}');
            int close = last > 0 ? text.LastIndexOf('}', last - 1) : -1;
            if (close < 0) { Log("! " + kv.Key + ": 형식을 알 수 없어 건너뜀"); continue; }
            Backup(gameDir, kv.Key, record);
            text = text.Substring(0, close).TrimEnd(' ', '\t') + add.ToString().TrimStart('\r', '\n') + "    " + text.Substring(close);
            var outb = new List<byte> { 0xFF, 0xFE };
            outb.AddRange(Encoding.Unicode.GetBytes(text));
            File.WriteAllBytes(path, outb.ToArray());
            Log("빠진 문구 추가: " + kv.Key);
            count++;
        }
        kvPending.Clear();
    }

    // LEGACY|폴더|지울파일;지울파일 — 예전 bat 패치가 남긴 백업으로 원본을 되돌림
    static void Legacy(string gameDir, string[] c)
    {
        var bdir = Path.Combine(gameDir, Rel(c[1]));
        if (!Directory.Exists(bdir)) return;
        Log("예전 패치(" + c[1] + ")를 먼저 되돌립니다...");
        foreach (var f in Directory.GetFiles(bdir, "*", SearchOption.AllDirectories))
        {
            var rel = f.Substring(bdir.Length).TrimStart(Path.DirectorySeparatorChar);
            File.Copy(f, Path.Combine(gameDir, rel), true);
        }
        if (c.Length > 2)
            foreach (var d in c[2].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = Path.Combine(gameDir, Rel(d.Trim()));
                if (File.Exists(p)) File.Delete(p);
            }
        Directory.Delete(bdir, true);
    }

    // ---------------------------------------------------------------- 복원
    public static bool Restore(string gameDir)
    {
        if (IsGameRunning()) { Log("! 게임이 실행 중입니다. 게임을 끄고 다시 시도하세요."); return false; }
        var rp = RecordPath(gameDir);
        if (!File.Exists(rp)) { Log("패치되어 있지 않습니다. (복원 불필요)"); return true; }
        int ok = 0, miss = 0;
        foreach (var line in File.ReadAllLines(rp).Skip(1))
        {
            if (line.Length < 3) continue;
            var path = Path.Combine(gameDir, Rel(line.Substring(2)));
            if (line[0] == 'B')
            {
                var bak = path + BackupExt;
                if (File.Exists(bak)) { File.Copy(bak, path, true); File.Delete(bak); ok++; }
                else miss++;
            }
            else if (line[0] == 'N')
            {
                if (File.Exists(path)) File.Delete(path);
                ok++;
            }
        }
        File.Delete(rp);
        Log(ok + "개 파일을 원래대로 되돌렸습니다.");
        if (miss > 0) Log("! 백업이 없는 파일 " + miss + "개: 스팀에서 게임 파일 무결성 확인을 해 주세요.");
        return miss == 0;
    }
}
