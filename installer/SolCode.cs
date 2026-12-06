// =====================================================================
//  Signs of Life 전용 코드 패치 (kjpatch.txt의 SOLCODE 명령)
//    SOLCODE|원본exe MD5|원본 MonoGame.Framework.dll MD5|설명
//  - 캐릭터 이름 칸: 영문만 받던 필터를 글자(한글 포함)·숫자·띄어쓰기로
//  - 엔진(MonoGame SDL): 한글 조합 중인 글자(SDL_TEXTEDITING)를 받아 이름 칸에 표시
//  - 조합 중 백스페이스/엔터는 게임에 넘기지 않음 (앞 글자까지 지워지는 문제)
//  - 2초 동안 입력이 없으면 조합 중인 글자를 자동 확정 (imm32 ImmNotifyIME)
//  게임 원본 파일을 배포하지 않고 사용자 PC에서 직접 고친다.
// =====================================================================
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class SolCode
{
    const string ExeRel = "Signs of Life.exe";
    const string DllRel = "MonoGame.Framework.dll";

    public static bool? Apply(string gameDir, string[] c, List<string> record)
    {
        string exe = Path.Combine(gameDir, ExeRel), dll = Path.Combine(gameDir, DllRel);
        if (!File.Exists(exe) || !File.Exists(dll)) { Patcher.Log("! exe 또는 MonoGame.Framework.dll 없음 → 건너뜀"); return false; }
        string he = Patcher.Md5(exe), hd = Patcher.Md5(dll);
        if (he != c[1] || hd != c[2])
        {
            if (IsDone(dll))
            {
                if (Has(exe, System.Text.Encoding.Unicode.GetBytes("[ 활성 효과 ]"))) { Patcher.Log("이미 적용: " + c[3]); return null; }
                Patcher.Log("! 예전 버전 한글패치가 적용되어 있습니다. [복원] 후 다시 [설치]해 주세요.");
                return false;
            }
            Patcher.Log("! 게임 버전이 달라 건너뜀: " + c[3]);
            return false;
        }

        byte[] exeBytes = File.ReadAllBytes(exe), dllBytes = File.ReadAllBytes(dll);
        PatchNameFilter(exeBytes);

        var res = new MemResolver();
        res.AddSearchDirectory(gameDir);
        var mg = ModuleDefinition.ReadModule(new MemoryStream(dllBytes), new ReaderParameters { AssemblyResolver = res, ReadingMode = ReadingMode.Immediate });
        var fld = PatchEngine(mg);
        var ms1 = new MemoryStream(); mg.Write(ms1);
        byte[] newDll = ms1.ToArray();
        mg.Dispose();

        // 고친 엔진을 메모리에서 바로 참조 (디스크 파일을 열어 두지 않도록)
        var mg2 = ModuleDefinition.ReadModule(new MemoryStream(newDll), new ReaderParameters { AssemblyResolver = res, ReadingMode = ReadingMode.Immediate });
        res.Add(mg2.Assembly);
        var fld2 = mg2.GetType("Microsoft.Xna.Framework.GameWindow").Fields.First(f => f.Name == "ImeComposition");

        var ex = ModuleDefinition.ReadModule(new MemoryStream(exeBytes), new ReaderParameters { AssemblyResolver = res, ReadingMode = ReadingMode.Immediate });
        PatchDrawName(ex, fld2);
        PatchSpeaker(ex);
        PatchIntroFont(ex);
        int ns = PatchStrings(ex);
        Patcher.Log("  화면 문구 " + ns + "곳 한글화");
        var ms2 = new MemoryStream(); ex.Write(ms2);
        ex.Dispose(); mg2.Dispose(); res.Dispose();
        GC.Collect(); GC.WaitForPendingFinalizers();

        Patcher.Backup(gameDir, DllRel, record);
        Patcher.Backup(gameDir, ExeRel, record);
        File.WriteAllBytes(dll, newDll);
        File.WriteAllBytes(exe, ms2.ToArray());
        Patcher.Log("적용: " + c[3]);
        return true;
    }

    static bool Has(string path, byte[] m)
    {
        try
        {
            var b = File.ReadAllBytes(path);
            for (int i = 0; i + m.Length <= b.Length; i++)
            {
                int k = 0; while (k < m.Length && b[i + k] == m[k]) k++;
                if (k == m.Length) return true;
            }
        }
        catch { }
        return false;
    }

    static bool IsDone(string dll)
    {
        try
        {
            var b = File.ReadAllBytes(dll);
            var m = System.Text.Encoding.ASCII.GetBytes("ImeComposition");
            for (int i = 0; i + m.Length <= b.Length; i++)
            {
                int k = 0; while (k < m.Length && b[i + k] == m[k]) k++;
                if (k == m.Length) return true;
            }
        }
        catch { }
        return false;
    }

    // CreateCharacterMenu.EventInput_CharEntered: A-Z/a-z/공백 비교 → IsLetter/IsDigit/공백
    static void PatchNameFilter(byte[] d)
    {
        const int at = 0xE35BF;
        var orig = Hex("081f413205081f5a310f081f613205081f7a3105081f20335b");
        var neu = Hex("000000000828f30d000a2d0d0828f40d000a2d05081f20335b");
        for (int i = 0; i < orig.Length; i++)
            if (d[at + i] != orig[i]) throw new Exception("이름 필터 위치의 바이트가 예상과 다름");
        Array.Copy(neu, 0, d, at, neu.Length);
    }

    static byte[] Hex(string s)
    {
        var b = new byte[s.Length / 2];
        for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
        return b;
    }

    static OpCode Long(OpCode o)
    {
        switch (o.Code)
        {
            case Code.Br_S: return OpCodes.Br; case Code.Brtrue_S: return OpCodes.Brtrue; case Code.Brfalse_S: return OpCodes.Brfalse;
            case Code.Bne_Un_S: return OpCodes.Bne_Un; case Code.Beq_S: return OpCodes.Beq; case Code.Blt_S: return OpCodes.Blt;
            case Code.Bgt_S: return OpCodes.Bgt; case Code.Ble_S: return OpCodes.Ble; case Code.Bge_S: return OpCodes.Bge;
            case Code.Leave_S: return OpCodes.Leave; case Code.Blt_Un_S: return OpCodes.Blt_Un; case Code.Bge_Un_S: return OpCodes.Bge_Un;
            case Code.Bgt_Un_S: return OpCodes.Bgt_Un; case Code.Ble_Un_S: return OpCodes.Ble_Un;
        }
        return o;
    }

    static MethodDefinition PInvoke(TypeDefinition t, string name, ModuleReference mod, TypeReference ret, params TypeReference[] ps)
    {
        var md = new MethodDefinition(name, MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.PInvokeImpl, ret);
        md.ImplAttributes = MethodImplAttributes.PreserveSig;
        md.PInvokeInfo = new PInvokeInfo(PInvokeAttributes.CallConvWinapi | PInvokeAttributes.NoMangle, name, mod);
        foreach (var p in ps) md.Parameters.Add(new ParameterDefinition(p));
        t.Methods.Add(md);
        return md;
    }

    static FieldDefinition PatchEngine(ModuleDefinition mg)
    {
        var ts = mg.TypeSystem;
        var gw = mg.GetType("Microsoft.Xna.Framework.GameWindow");
        var fld = new FieldDefinition("ImeComposition", FieldAttributes.Public | FieldAttributes.Static, ts.String);
        gw.Fields.Add(fld);
        var plat = mg.GetType("Microsoft.Xna.Framework.SdlGamePlatform");
        var loop = plat.Methods.First(m => m.Name == "SdlRunLoop");
        var ins = loop.Body.Instructions;

        MethodReference readByte = null, copy = null, utf8 = null, getStr = null, opExp = null;
        FieldReference fText = null, fBuf = null, fElem = null, fType = null;
        foreach (var i in ins)
        {
            var mr = i.Operand as MethodReference;
            if (mr != null)
            {
                if (mr.Name == "ReadByte") readByte = mr;
                if (mr.Name == "Copy" && mr.DeclaringType.Name == "Marshal") copy = mr;
                if (mr.Name == "get_UTF8") utf8 = mr;
                if (mr.Name == "GetString") getStr = mr;
                if (mr.Name == "op_Explicit" && mr.DeclaringType.Name == "IntPtr") opExp = mr;
            }
            var f = i.Operand as FieldReference;
            if (f != null)
            {
                if (f.Name == "Text" && f.DeclaringType.Name == "Event") fText = f;
                if (f.Name == "Text" && f.DeclaringType.Name == "TextInputEvent") fBuf = f;
                if (f.Name == "FixedElementField") fElem = f;
                if (f.Name == "Type" && f.DeclaringType.Name == "Event") fType = f;
            }
        }
        if (readByte == null || copy == null || utf8 == null || getStr == null || opExp == null || fText == null || fBuf == null || fElem == null || fType == null)
            throw new Exception("엔진 코드 구조가 예상과 다름");
        var intPtr = opExp.ReturnType;

        var envT = new TypeReference("System", "Environment", mg, ts.CoreLibrary);
        var tick = new MethodReference("get_TickCount", ts.Int32, envT) { HasThis = false };
        var nullOrEmpty = new MethodReference("IsNullOrEmpty", ts.Boolean, ts.String) { HasThis = false };
        nullOrEmpty.Parameters.Add(new ParameterDefinition(ts.String));
        var tickFld = new FieldDefinition("__imeTick", FieldAttributes.Private | FieldAttributes.Static, ts.Int32);
        plat.Fields.Add(tickFld);

        // static void __ImeSet(IntPtr p): UTF-8 조합 문자열 저장
        var h = new MethodDefinition("__ImeSet", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Void);
        h.Parameters.Add(new ParameterDefinition("p", ParameterAttributes.None, intPtr));
        var vn = new VariableDefinition(ts.Int32); var vb = new VariableDefinition(new ArrayType(ts.Byte));
        h.Body.Variables.Add(vn); h.Body.Variables.Add(vb); h.Body.InitLocals = true;
        var il = h.Body.GetILProcessor();
        var check = il.Create(OpCodes.Ldarg_0); var inc = il.Create(OpCodes.Ldloc, vn);
        il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Stloc, vn)); il.Append(il.Create(OpCodes.Br, check));
        il.Append(inc); il.Append(il.Create(OpCodes.Ldc_I4_1)); il.Append(il.Create(OpCodes.Add)); il.Append(il.Create(OpCodes.Stloc, vn));
        il.Append(check); il.Append(il.Create(OpCodes.Ldloc, vn)); il.Append(il.Create(OpCodes.Call, readByte)); il.Append(il.Create(OpCodes.Brtrue, inc));
        il.Append(il.Create(OpCodes.Ldloc, vn)); il.Append(il.Create(OpCodes.Newarr, ts.Byte)); il.Append(il.Create(OpCodes.Stloc, vb));
        il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Ldloc, vb)); il.Append(il.Create(OpCodes.Ldc_I4_0)); il.Append(il.Create(OpCodes.Ldloc, vn)); il.Append(il.Create(OpCodes.Call, copy));
        il.Append(il.Create(OpCodes.Call, utf8)); il.Append(il.Create(OpCodes.Ldloc, vb)); il.Append(il.Create(OpCodes.Callvirt, getStr)); il.Append(il.Create(OpCodes.Stsfld, fld));
        il.Append(il.Create(OpCodes.Call, tick)); il.Append(il.Create(OpCodes.Stsfld, tickFld));
        il.Append(il.Create(OpCodes.Ret));
        plat.Methods.Add(h);

        // static void __ImeIdle(): 2초 동안 그대로면 조합 확정
        var imm = new ModuleReference("imm32.dll"); var u32 = new ModuleReference("user32.dll");
        mg.ModuleReferences.Add(imm); mg.ModuleReferences.Add(u32);
        var gAct = PInvoke(plat, "GetActiveWindow", u32, intPtr);
        var iGet = PInvoke(plat, "ImmGetContext", imm, intPtr, intPtr);
        var iNot = PInvoke(plat, "ImmNotifyIME", imm, ts.Boolean, intPtr, ts.Int32, ts.Int32, ts.Int32);
        var iRel = PInvoke(plat, "ImmReleaseContext", imm, ts.Boolean, intPtr, intPtr);
        var tm = new MethodDefinition("__ImeIdle", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Void);
        var vh = new VariableDefinition(intPtr); var vc = new VariableDefinition(intPtr);
        tm.Body.Variables.Add(vh); tm.Body.Variables.Add(vc); tm.Body.InitLocals = true;
        var t2 = tm.Body.GetILProcessor(); var end = t2.Create(OpCodes.Ret);
        t2.Append(t2.Create(OpCodes.Ldsfld, fld)); t2.Append(t2.Create(OpCodes.Call, nullOrEmpty)); t2.Append(t2.Create(OpCodes.Brtrue, end));
        t2.Append(t2.Create(OpCodes.Call, tick)); t2.Append(t2.Create(OpCodes.Ldsfld, tickFld)); t2.Append(t2.Create(OpCodes.Sub)); t2.Append(t2.Create(OpCodes.Ldc_I4, 2000)); t2.Append(t2.Create(OpCodes.Blt, end));
        t2.Append(t2.Create(OpCodes.Call, tick)); t2.Append(t2.Create(OpCodes.Stsfld, tickFld));
        t2.Append(t2.Create(OpCodes.Call, gAct)); t2.Append(t2.Create(OpCodes.Stloc, vh));
        t2.Append(t2.Create(OpCodes.Ldloc, vh)); t2.Append(t2.Create(OpCodes.Call, iGet)); t2.Append(t2.Create(OpCodes.Stloc, vc));
        t2.Append(t2.Create(OpCodes.Ldloc, vc)); t2.Append(t2.Create(OpCodes.Brfalse, end));
        t2.Append(t2.Create(OpCodes.Ldloc, vc)); t2.Append(t2.Create(OpCodes.Ldc_I4, 0x15)); t2.Append(t2.Create(OpCodes.Ldc_I4_1)); t2.Append(t2.Create(OpCodes.Ldc_I4_0)); t2.Append(t2.Create(OpCodes.Call, iNot)); t2.Append(t2.Create(OpCodes.Pop));
        t2.Append(t2.Create(OpCodes.Ldloc, vh)); t2.Append(t2.Create(OpCodes.Ldloc, vc)); t2.Append(t2.Create(OpCodes.Call, iRel)); t2.Append(t2.Create(OpCodes.Pop));
        t2.Append(end);
        plat.Methods.Add(tm);

        var p = loop.Body.GetILProcessor();
        var v0 = loop.Body.Variables[0];
        var c771 = ins.First(i => i.OpCode == OpCodes.Ldc_I4 && (int)i.Operand == 771);
        var target771 = c771.Previous.Previous;
        var loopEnd = ins.First(i => i.OpCode == OpCodes.Ldsfld && ((FieldReference)i.Operand).Name == "PollEvent");
        var isCtl = ins.First(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "IsControl");

        // TEXTEDITING(770) 처리 블록
        var first = p.Create(OpCodes.Ldloc, v0);
        var block = new List<Instruction> { first, p.Create(OpCodes.Ldfld, fType), p.Create(OpCodes.Ldc_I4, 770), p.Create(OpCodes.Bne_Un, target771),
            p.Create(OpCodes.Ldloca, v0), p.Create(OpCodes.Ldflda, fText), p.Create(OpCodes.Ldflda, fBuf), p.Create(OpCodes.Ldflda, fElem),
            p.Create(OpCodes.Conv_U), p.Create(OpCodes.Call, opExp), p.Create(OpCodes.Call, h), p.Create(OpCodes.Br, loopEnd) };
        foreach (var i in ins) if (i.Operand == target771) i.Operand = first;
        foreach (var b in block) p.InsertBefore(target771, b);

        // 조합 중에는 KEYDOWN 제어문자(백스페이스 등)를 넘기지 않음
        var brf = isCtl.Next;
        p.InsertAfter(brf, p.Create(OpCodes.Brfalse, loopEnd));
        p.InsertAfter(brf, p.Create(OpCodes.Call, nullOrEmpty));
        p.InsertAfter(brf, p.Create(OpCodes.Ldsfld, fld));

        // 루프 시작마다 자동 확정 검사
        p.InsertBefore(ins[0], p.Create(OpCodes.Call, tm));

        // TEXTINPUT(771)이 오면 조합 문자열 비움
        var bne = c771.Next;
        p.InsertAfter(bne, p.Create(OpCodes.Stsfld, fld));
        p.InsertAfter(bne, p.Create(OpCodes.Ldstr, ""));

        foreach (var i in ins) i.OpCode = Long(i.OpCode);
        return fld;
    }

    // CreateCharacterMenu.DrawPlayerName: 이름 + 조합 중 글자
    static void PatchDrawName(ModuleDefinition ex, FieldDefinition fld)
    {
        var menu = ex.GetType("SignsOfLife.UI.Menus.CreateCharacterMenu");
        var dpn = menu.Methods.First(m => m.Name == "DrawPlayerName");
        var ld = dpn.Body.Instructions.First(i => i.OpCode == OpCodes.Ldfld && ((FieldReference)i.Operand).Name == "_playerName");
        var concat = (MethodReference)dpn.Body.Instructions.First(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "Concat").Operand;
        var p = dpn.Body.GetILProcessor();
        p.InsertAfter(ld, p.Create(OpCodes.Call, concat));
        p.InsertAfter(ld, p.Create(OpCodes.Ldsfld, ex.ImportReference(fld)));
        foreach (var i in dpn.Body.Instructions) i.OpCode = Long(i.OpCode);
    }

    // DialogueBox.DisplaySpeakerName: 코드에 박힌 화자 이름을 한글로 표시 (내부 비교용 값은 그대로)
    // 인트로 컷신 자막 글꼴을 20 → 30 크기로 키움
    static void PatchIntroFont(ModuleDefinition ex)
    {
        var ch = ex.GetType("SignsOfLife.ContentHandler");
        var load = ch.Methods.First(x => x.Name == "HackyLoadFonts");
        var fs = (FieldReference)load.Body.Instructions.First(i => i.OpCode == OpCodes.Ldsfld && ((FieldReference)i.Operand).Name == "RussoOneFontSystem").Operand;
        var gf = (MethodReference)load.Body.Instructions.First(i => i.OpCode == OpCodes.Callvirt && ((MethodReference)i.Operand).Name == "GetFont").Operand;
        var m = ex.GetType("SignsOfLife.Cutscenes.CS_HephaestusIntro").Methods.First(x => x.Name == "DrawScreenOver");
        var med = m.Body.Instructions.First(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "get_SpriteFontMedium");
        var p = m.Body.GetILProcessor();
        var after = med.Next;
        var useSys = p.Create(OpCodes.Ldc_I4, 30);
        // RussoOneFontSystem이 있으면 GetFont(30), 없으면 원래 Medium 글꼴
        var head = p.Create(OpCodes.Ldsfld, fs);
        foreach (var i in m.Body.Instructions) if (i.Operand == med) i.Operand = head;
        p.InsertBefore(med, head);
        p.InsertBefore(med, p.Create(OpCodes.Dup));
        p.InsertBefore(med, p.Create(OpCodes.Brtrue, useSys));
        p.InsertBefore(med, p.Create(OpCodes.Pop));
        p.InsertAfter(med, p.Create(OpCodes.Br, after));
        var br = med.Next;
        p.InsertAfter(br, useSys);
        p.InsertAfter(useSys, p.Create(OpCodes.Callvirt, gf));
        foreach (var i in m.Body.Instructions) i.OpCode = Long(i.OpCode);
    }

    static void PatchSpeaker(ModuleDefinition ex)
    {
        var box = ex.GetType("SignsOfLife.Dialogue.DialogueBox");
        var m = box.Methods.First(x => x.Name == "DisplaySpeakerName");
        var eq = (MethodReference)m.Body.Instructions.First(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "op_Equality").Operand;
        var p = m.Body.GetILProcessor();
        var first = m.Body.Instructions[0];
        string[] map = { "Dr. Stein", "슈타인 박사", "Larry", "래리", "Billy", "빌리", "Aethon", "아이톤" };
        for (int k = 0; k < map.Length; k += 2)
        {
            var next = p.Create(OpCodes.Nop);
            p.InsertBefore(first, p.Create(OpCodes.Ldarg_0));
            p.InsertBefore(first, p.Create(OpCodes.Ldstr, map[k]));
            p.InsertBefore(first, p.Create(OpCodes.Call, eq));
            p.InsertBefore(first, p.Create(OpCodes.Brfalse, next));
            p.InsertBefore(first, p.Create(OpCodes.Ldstr, map[k + 1]));
            p.InsertBefore(first, p.Create(OpCodes.Ret));
            p.InsertBefore(first, next);
        }
        foreach (var i in m.Body.Instructions) i.OpCode = Long(i.OpCode);
    }

    // 실행 파일에 직접 박힌 화면 문구를 메서드 단위로 한글로 교체 (ExeStrings.cs)
    static int PatchStrings(ModuleDefinition ex)
    {
        var map = new Dictionary<string, Dictionary<string, string>>();
        var t = ExeStrings.Table;
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            Dictionary<string, string> d;
            if (!map.TryGetValue(t[i], out d)) { d = new Dictionary<string, string>(); map[t[i]] = d; }
            d[t[i + 1]] = t[i + 2];
        }
        int n = 0;
        foreach (var ty in ex.GetTypes())
            foreach (var m in ty.Methods)
            {
                if (!m.HasBody) continue;
                Dictionary<string, string> d1 = null, d2 = null;
                map.TryGetValue(ty.Name + "::" + m.Name, out d1);
                map.TryGetValue("*::" + m.Name, out d2);
                if (d1 == null && d2 == null) continue;
                foreach (var ins in m.Body.Instructions)
                {
                    if (ins.OpCode != OpCodes.Ldstr) continue;
                    var s0 = (string)ins.Operand; string ko;
                    if ((d1 != null && d1.TryGetValue(s0, out ko)) || (d2 != null && d2.TryGetValue(s0, out ko))) { ins.Operand = ko; n++; }
                }
            }
        return n;
    }
}

class MemResolver : DefaultAssemblyResolver
{
    public void Add(AssemblyDefinition a) { RegisterAssembly(a); }
}
