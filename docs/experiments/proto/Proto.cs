// 使い捨てプロトタイプ。実験の判断材料を取るためだけのコード。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ModProto
{
    public sealed class Placed
    {
        public string Label;
        public GameObject Root;
        public readonly List<Object> Owned = new List<Object>();
        public readonly List<Object> Borrowed = new List<Object>();
        public readonly List<string> Notes = new List<string>();
    }

    public static class P
    {
        static readonly Dictionary<string, List<string>> Index = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public static readonly List<Placed> All = new List<Placed>();
        public static bool Mips = true;
        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "toondress_shadow.tex", "toondressa_shadow.tex" },
        };

        // ---------------- VFS ----------------
        public static string BuildIndex(string roots)
        {
            var sw = Stopwatch.StartNew();
            Index.Clear();
            int n = 0;
            foreach (var root in roots.Split(';'))
            {
                foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    var key = Path.GetFileName(f);
                    if (!Index.TryGetValue(key, out var l)) Index[key] = l = new List<string>(1);
                    l.Add(f);
                    n++;
                }
            }
            foreach (var l in Index.Values) if (l.Count > 1) l.Sort(StringComparer.OrdinalIgnoreCase);
            return $"files={n} names={Index.Count} collisions={Index.Values.Count(x => x.Count > 1)} ms={sw.ElapsedMilliseconds}";
        }

        public static string Resolve(string name, string fromDir)
        {
            if (!Index.TryGetValue(name, out var l)) return null;
            if (l.Count == 1 || fromDir == null) return l[0];
            string best = l[0]; int bestLen = -1;
            foreach (var c in l)
            {
                var d = Path.GetDirectoryName(c);
                int k = 0, m = Math.Min(d.Length, fromDir.Length);
                while (k < m && char.ToLowerInvariant(d[k]) == char.ToLowerInvariant(fromDir[k])) k++;
                if (k > bestLen) { bestLen = k; best = c; }
            }
            return best;
        }

        // ---------------- menu scan ----------------
        sealed class MenuEntry { public string Path, Name, Category, Model, Icon; public long Ticks; }

        public static string ScanMenus(string cachePath)
        {
            var sb = new StringBuilder();
            var menus = Index.Where(kv => kv.Key.EndsWith(".menu", StringComparison.OrdinalIgnoreCase)).SelectMany(kv => kv.Value).ToList();
            var sw = Stopwatch.StartNew();
            var list = new List<MenuEntry>(menus.Count);
            int err = 0;
            foreach (var p in menus)
            {
                try { list.Add(ParseMenuHeader(p)); } catch { err++; }
            }
            var tParse = sw.ElapsedMilliseconds;
            sw.Restart();
            foreach (var e in list) e.Ticks = File.GetLastWriteTimeUtc(e.Path).Ticks;
            var tStat = sw.ElapsedMilliseconds;
            sw.Restart();
            using (var w = new BinaryWriter(File.Create(cachePath), Encoding.UTF8))
            {
                w.Write(list.Count);
                foreach (var e in list) { w.Write(e.Path); w.Write(e.Ticks); w.Write(e.Name ?? ""); w.Write(e.Category ?? ""); w.Write(e.Model ?? ""); w.Write(e.Icon ?? ""); }
            }
            var tWrite = sw.ElapsedMilliseconds;
            sw.Restart();
            var back = new List<MenuEntry>();
            using (var r = new BinaryReader(File.OpenRead(cachePath), Encoding.UTF8))
            {
                int c = r.ReadInt32();
                for (int i = 0; i < c; i++) back.Add(new MenuEntry { Path = r.ReadString(), Ticks = r.ReadInt64(), Name = r.ReadString(), Category = r.ReadString(), Model = r.ReadString(), Icon = r.ReadString() });
            }
            var tRead = sw.ElapsedMilliseconds;
            sw.Restart();
            int stale = 0;
            foreach (var e in back) if (File.GetLastWriteTimeUtc(e.Path).Ticks != e.Ticks) stale++;
            var tValidate = sw.ElapsedMilliseconds;
            sb.Append($"menus={menus.Count} parsed={list.Count} err={err} parseMs={tParse} statMs={tStat} cacheWriteMs={tWrite} cacheReadMs={tRead} validateMs={tValidate} stale={stale} cacheBytes={new FileInfo(cachePath).Length}");
            sb.Append(" withModel=" + list.Count(x => !string.IsNullOrEmpty(x.Model)));
            sb.Append(" withIcon=" + list.Count(x => !string.IsNullOrEmpty(x.Icon)));
            sb.Append(" modelResolvable=" + list.Count(x => !string.IsNullOrEmpty(x.Model) && Index.ContainsKey(x.Model.EndsWith(".model", StringComparison.OrdinalIgnoreCase) ? x.Model : x.Model + ".model")));
            return sb.ToString();
        }

        static MenuEntry ParseMenuHeader(string path)
        {
            var e = new MenuEntry { Path = path };
            using (var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(path)), Encoding.UTF8))
            {
                if (r.ReadString() != "CM3D2_MENU") throw new InvalidDataException("header");
                r.ReadInt32(); r.ReadString(); e.Name = r.ReadString(); e.Category = r.ReadString(); r.ReadString(); r.ReadInt32();
                while (true)
                {
                    int n = r.ReadByte();
                    if (n == 0) break;
                    var a = new string[n];
                    for (int i = 0; i < n; i++) a[i] = r.ReadString();
                    var c = a[0];
                    if (c == "end") break;
                    if (c == "additem" && e.Model == null && n > 1) e.Model = a[1];
                    else if ((c == "icon" || c == "icons") && n > 1) e.Icon = a[1];
                    else if (c == "category" && n > 1) e.Category = a[1];
                }
            }
            return e;
        }

        // ---------------- tex ----------------
        public static Texture2D ReadTex(byte[] b, string name, out string info)
        {
            using (var r = new BinaryReader(new MemoryStream(b), Encoding.UTF8))
            {
                if (r.ReadString() != "CM3D2_TEX") throw new InvalidDataException("tex header");
                int ver = r.ReadInt32(); r.ReadString();
                int w = 0, h = 0; var fmt = TextureFormat.ARGB32;
                if (ver >= 1010)
                {
                    if (ver >= 1011) { int n = r.ReadInt32(); r.ReadBytes(16 * n); }
                    w = r.ReadInt32(); h = r.ReadInt32(); fmt = (TextureFormat)r.ReadInt32();
                }
                int len = r.ReadInt32();
                var data = r.ReadBytes(len);
                if (r.BaseStream.Position != b.Length) throw new InvalidDataException("tex tail " + (b.Length - r.BaseStream.Position));
                if (fmt != TextureFormat.ARGB32 && fmt != TextureFormat.RGB24) throw new NotSupportedException("fmt " + fmt);
                var t = new Texture2D(2, 2, fmt == TextureFormat.RGB24 ? TextureFormat.RGB24 : TextureFormat.RGBA32, Mips);
                t.LoadImage(data, true);
                t.name = "MP:" + name;
                t.wrapMode = TextureWrapMode.Clamp;
                info = $"v{ver} {t.width}x{t.height} mips={t.mipmapCount} fmt={t.format}";
                return t;
            }
        }

        static Texture GetTexture(Placed pl, string texName, string fromDir)
        {
            var file = texName.EndsWith(".tex", StringComparison.OrdinalIgnoreCase) ? texName : texName + ".tex";
            if (file.Equals("notex.tex", StringComparison.OrdinalIgnoreCase)) return null;
            var path = Resolve(file, fromDir);
            if (path != null)
            {
                var t = ReadTex(File.ReadAllBytes(path), file, out _);
                pl.Owned.Add(t);
                return t;
            }
            var crcName = Alias.TryGetValue(file, out var al) ? al : file;
            if (GameResource.ExistsFile(crcName))
            {
                var t = GameResource.LoadAsset<Texture2D>(crcName);
                if (t != null) { pl.Borrowed.Add(t); pl.Notes.Add("crc:" + crcName); return t; }
            }
            pl.Notes.Add("missing:" + file);
            return null;
        }

        // ---------------- mate ----------------
        public sealed class Prop { public string Type, Name, Tex; public Vector4 V; public float F; public Vector2 Off, Scl; }
        public sealed class Mate { public string Name, Shader, Def; public List<Prop> Props = new List<Prop>(); public List<KeyValuePair<string, bool>> Keywords = new List<KeyValuePair<string, bool>>(); }

        public static Mate ReadMateBody(BinaryReader r)
        {
            var m = new Mate { Name = r.ReadString(), Shader = r.ReadString(), Def = r.ReadString() };
            if (m.Name.StartsWith("gp03_") && r.ReadBoolean()) r.ReadSingle();
            while (true)
            {
                var t = r.ReadString();
                if (t == "end") break;
                var p = new Prop { Type = t, Name = r.ReadString() };
                switch (t)
                {
                    case "tex":
                        var sub = r.ReadString();
                        if (sub == "tex2d") { p.Tex = r.ReadString(); r.ReadString(); p.Off = new Vector2(r.ReadSingle(), r.ReadSingle()); p.Scl = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                        else if (sub == "texRT") { r.ReadString(); r.ReadString(); p.Type = "texRT"; }
                        else p.Type = "texnull";
                        break;
                    case "col": case "vec": p.V = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); break;
                    case "f": case "range": p.F = r.ReadSingle(); break;
                    case "tex_offset": case "tex_scale": p.Off = new Vector2(r.ReadSingle(), r.ReadSingle()); break;
                    case "keyword":
                        int n = r.ReadInt32();
                        for (int i = 0; i < n; i++) m.Keywords.Add(new KeyValuePair<string, bool>(r.ReadString(), r.ReadBoolean()));
                        continue;
                    default: throw new InvalidDataException("prop type " + t);
                }
                m.Props.Add(p);
            }
            return m;
        }

        public static Mate ReadMateFile(string path)
        {
            using (var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(path)), Encoding.UTF8))
            {
                if (r.ReadString() != "CM3D2_MATERIAL") throw new InvalidDataException("mate header");
                r.ReadInt32(); r.ReadString();
                return ReadMateBody(r);
            }
        }

        static Shader FindShader(string name)
        {
            var s = Shader.Find(name);
            if (s != null) return s;
            return Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(x => x.name == name);
        }

        static int BaseQueue(string sh) => sh.Contains("Trans") ? 3000 : sh.Contains("Cutout") ? 2450 : 2000;

        public static Material BuildMaterial(Placed pl, Mate m, string variant, string fromDir)
        {
            Material mat;
            var sh = m.Shader;
            if (sh.StartsWith("Unlit/"))
            {
                var s = FindShader(sh);
                mat = new Material(s ?? FindShader("Unlit/Texture"));
                ApplyGeneric(pl, mat, m, fromDir);
                mat.renderQueue = BaseQueue(sh.Replace("Transparent", "Trans"));
            }
            else if (variant == "A") mat = BuildMyUrp(pl, m, fromDir);
            else if (variant == "B") mat = BuildLit(pl, m, fromDir);
            else mat = BuildMToon(pl, m, fromDir);
            mat.name = "MP:" + m.Name;
            pl.Owned.Add(mat);
            return mat;
        }

        static void ApplyGeneric(Placed pl, Material mat, Mate m, string fromDir)
        {
            foreach (var p in m.Props)
            {
                switch (p.Type)
                {
                    case "tex":
                        if (!mat.HasProperty(p.Name)) break;
                        mat.SetTexture(p.Name, GetTexture(pl, p.Tex, fromDir));
                        mat.SetTextureOffset(p.Name, p.Off); mat.SetTextureScale(p.Name, p.Scl);
                        break;
                    case "texnull": if (mat.HasProperty(p.Name)) mat.SetTexture(p.Name, null); break;
                    case "col": if (mat.HasProperty(p.Name)) mat.SetColor(p.Name, p.V); break;
                    case "vec": if (mat.HasProperty(p.Name)) mat.SetVector(p.Name, p.V); break;
                    case "f": case "range": if (mat.HasProperty(p.Name)) mat.SetFloat(p.Name, p.F); break;
                }
            }
        }

        static Material BuildMyUrp(Placed pl, Mate m, string fromDir)
        {
            var sh = m.Shader;
            var mat = new Material(FindShader(sh.Contains("Outline") ? "MyURP/MyURPOutlineShader" : "MyURP/MyURPShader"));
            ApplyGeneric(pl, mat, m, fromDir);
            SetKw(mat, "_USE_LIGHT_MAP_TEX", sh.Contains("Lightmap"));
            SetKw(mat, "_ALPHATEST_ON", sh.Contains("Cutout"));
            SetKw(mat, "_USE_REFLECTION_MAP", sh.Contains("EzRiflect"));
            SetKw(mat, "_USE_TOON_RAMP_TEX", sh.Contains("Toony"));
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (sh.Contains("Trans")) { mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0); }
            else { mat.SetFloat("_SrcBlend", (float)BlendMode.One); mat.SetFloat("_DstBlend", (float)BlendMode.Zero); mat.SetFloat("_ZWrite", 1); }
            var hiPow = m.Props.FirstOrDefault(p => p.Name == "_HiPow");
            if (hiPow != null) mat.SetFloat("_HiPow", Mathf.InverseLerp(0.001f, 50f, hiPow.F));
            mat.renderQueue = BaseQueue(sh);
            return mat;
        }

        static void SetKw(Material m, string k, bool on)
        {
            if (on) m.EnableKeyword(k); else m.DisableKeyword(k);
            if (m.HasProperty(k)) m.SetFloat(k, on ? 1 : 0);
        }

        static Material BuildLit(Placed pl, Mate m, string fromDir)
        {
            var sh = m.Shader;
            var mat = new Material(FindShader("Universal Render Pipeline/Lit"));
            var main = m.Props.FirstOrDefault(p => p.Type == "tex" && p.Name == "_MainTex");
            if (main != null) { var t = GetTexture(pl, main.Tex, fromDir); mat.SetTexture("_BaseMap", t); mat.SetTexture("_MainTex", t); }
            var col = m.Props.FirstOrDefault(p => p.Type == "col" && p.Name == "_Color");
            if (col != null) { mat.SetColor("_BaseColor", col.V); mat.SetColor("_Color", col.V); }
            mat.SetFloat("_Smoothness", 0.1f); mat.SetFloat("_Metallic", 0f);
            if (sh.Contains("Cutout"))
            {
                mat.SetFloat("_AlphaClip", 1); mat.EnableKeyword("_ALPHATEST_ON");
                var c = m.Props.FirstOrDefault(p => p.Name == "_Cutoff"); mat.SetFloat("_Cutoff", c?.F ?? 0.5f);
            }
            if (sh.Contains("Trans"))
            {
                mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.SetOverrideTag("RenderType", "Transparent");
            }
            mat.renderQueue = BaseQueue(sh);
            return mat;
        }

        static Material BuildMToon(Placed pl, Mate m, string fromDir)
        {
            var sh = m.Shader;
            var mat = new Material(FindShader("CRC3D3/MToon10"));
            ApplyGeneric(pl, mat, m, fromDir);
            var shadow = m.Props.FirstOrDefault(p => p.Type == "col" && p.Name == "_ShadowColor");
            if (shadow != null) mat.SetColor("_ShadeColor", shadow.V);
            bool toony = sh.Contains("Toony");
            mat.SetFloat("_UseToonRamp", toony && mat.GetTexture("_ToonRamp") != null ? 1 : 0);
            mat.SetFloat("_UseShadowRateToon", toony ? 1 : 0);
            bool outline = sh.Contains("Outline");
            mat.SetFloat("_OutlineWidthMode", outline ? 1 : 0);
            if (outline) mat.EnableKeyword("_MTOON_OUTLINE_WORLD");
            var ow = m.Props.FirstOrDefault(p => p.Name == "_OutlineWidth");
            if (ow != null) mat.SetFloat("_OutlineWidth", ow.F);
            int mode = sh.Contains("Trans") ? 2 : sh.Contains("Cutout") ? 1 : 0;
            mat.SetFloat("_AlphaMode", mode);
            if (mode == 1) mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_M_CullMode", 2);
            mat.SetFloat("_M_SrcBlend", mode == 2 ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            mat.SetFloat("_M_DstBlend", mode == 2 ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            mat.SetFloat("_M_ZWrite", mode == 2 ? 0 : 1);
            mat.renderQueue = BaseQueue(sh);
            return mat;
        }

        // ---------------- model ----------------
        public static Placed LoadModel(string modelName, string variant, string fromDir = null)
        {
            var file = modelName.EndsWith(".model", StringComparison.OrdinalIgnoreCase) ? modelName : modelName + ".model";
            var path = File.Exists(modelName) ? modelName : Resolve(file, fromDir);
            if (path == null) throw new FileNotFoundException(file);
            var dir = Path.GetDirectoryName(path);
            var pl = new Placed { Label = Path.GetFileName(path) + "/" + variant };
            var root = new GameObject("MP:" + Path.GetFileNameWithoutExtension(path));
            pl.Root = root;
            try
            {
                ReadModelInto(pl, File.ReadAllBytes(path), variant, dir);
            }
            catch
            {
                Dispose(pl);
                throw;
            }
            All.Add(pl);
            return pl;
        }

        static void ReadModelInto(Placed pl, byte[] b, string variant, string dir)
        {
            var r = new BinaryReader(new MemoryStream(b), Encoding.UTF8);
            if (r.ReadString() != "CM3D2_MESH") throw new InvalidDataException("model header");
            int ver = r.ReadInt32();
            r.ReadString();
            var rootBoneName = r.ReadString();
            int nb = r.ReadInt32();
            string shadowMode = (2104 <= ver && ver < 2200) ? r.ReadString() : null;
            var bones = new Transform[nb];
            var byName = new Dictionary<string, Transform>();
            var scl = new Dictionary<string, Transform>();
            for (int i = 0; i < nb; i++)
            {
                var go = new GameObject(r.ReadString());
                go.transform.SetParent(pl.Root.transform, false);
                bones[i] = go.transform;
                byName[go.name] = go.transform;
                if (r.ReadByte() != 0)
                {
                    var s = new GameObject(go.name + "_SCL_");
                    s.transform.SetParent(go.transform, false);
                    scl[go.name] = s.transform;
                }
            }
            for (int i = 0; i < nb; i++)
            {
                int pi = r.ReadInt32();
                bones[i].SetParent(pi >= 0 ? bones[pi] : pl.Root.transform, false);
            }
            for (int i = 0; i < nb; i++)
            {
                bones[i].localPosition = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                bones[i].localRotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                if (ver >= 2001 && r.ReadBoolean()) bones[i].localScale = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            }
            int nv = r.ReadInt32(), nsub = r.ReadInt32(), nref = r.ReadInt32();
            if (!byName.TryGetValue(rootBoneName, out var meshRoot)) throw new InvalidDataException("root bone missing");
            var smr = meshRoot.gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.updateWhenOffscreen = true;
            smr.skinnedMotionVectors = false;
            smr.lightProbeUsage = LightProbeUsage.Off;
            smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (shadowMode != null) smr.shadowCastingMode = (ShadowCastingMode)Enum.Parse(typeof(ShadowCastingMode), shadowMode);
            var refs = new Transform[nref];
            for (int i = 0; i < nref; i++)
            {
                var n = r.ReadString();
                refs[i] = scl.TryGetValue(n, out var s) ? s : (byName.TryGetValue(n, out var t) ? t : null);
            }
            var bind = new Matrix4x4[nref];
            for (int i = 0; i < nref; i++) for (int j = 0; j < 16; j++) bind[i][j] = r.ReadSingle();
            var uvf = new bool[7];
            if (ver >= 2101) for (int i = 0; i < 7; i++) uvf[i] = r.ReadBoolean();
            var v = new Vector3[nv]; var nrm = new Vector3[nv]; var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++)
            {
                v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                for (int k = 0; k < 7; k++) if (uvf[k]) { r.ReadSingle(); r.ReadSingle(); }
            }
            int nt = r.ReadInt32();
            Vector4[] tan = null;
            if (nt > 0) { tan = new Vector4[nt]; for (int i = 0; i < nt; i++) tan[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
            var bw = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                bw[i].boneIndex0 = r.ReadUInt16(); bw[i].boneIndex1 = r.ReadUInt16(); bw[i].boneIndex2 = r.ReadUInt16(); bw[i].boneIndex3 = r.ReadUInt16();
                bw[i].weight0 = r.ReadSingle(); bw[i].weight1 = r.ReadSingle(); bw[i].weight2 = r.ReadSingle(); bw[i].weight3 = r.ReadSingle();
            }
            var mesh = new Mesh { name = "MP:" + pl.Root.name };
            pl.Owned.Add(mesh);
            mesh.vertices = v; mesh.normals = nrm; mesh.uv = uv;
            if (tan != null && tan.Length == nv) mesh.tangents = tan;
            mesh.boneWeights = bw; mesh.bindposes = bind;
            mesh.subMeshCount = nsub;
            for (int s = 0; s < nsub; s++)
            {
                int c = r.ReadInt32(); var tri = new int[c];
                for (int j = 0; j < c; j++) tri[j] = r.ReadUInt16();
                mesh.SetTriangles(tri, s);
            }
            if (tan == null || tan.Length != nv) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            smr.bones = refs;
            smr.sharedMesh = mesh;
            int nm = r.ReadInt32();
            var mats = new Material[nm];
            for (int i = 0; i < nm; i++) mats[i] = BuildMaterial(pl, ReadMateBody(r), variant, dir);
            smr.sharedMaterials = mats;
        }

        public static void Dispose(Placed pl)
        {
            if (pl.Root != null) Object.Destroy(pl.Root);
            foreach (var o in pl.Owned) if (o != null) Object.Destroy(o);
            foreach (var o in pl.Borrowed) if (o != null) GameResource.Release(o);
            pl.Owned.Clear(); pl.Borrowed.Clear();
        }

        public static string ClearAll()
        {
            int n = All.Count;
            foreach (var pl in All) Dispose(pl);
            All.Clear();
            return "cleared " + n;
        }

        // ---------------- placement helpers ----------------
        public static string Spawn(string model, string variant, float x, float y, float z, float rotY, float scale)
        {
            var pl = LoadModel(model, variant);
            pl.Root.transform.position = new Vector3(x, y, z);
            pl.Root.transform.rotation = Quaternion.Euler(0, rotY, 0);
            pl.Root.transform.localScale = Vector3.one * scale;
            var smr = pl.Root.GetComponentInChildren<SkinnedMeshRenderer>();
            return $"{pl.Label} verts={smr.sharedMesh.vertexCount} sub={smr.sharedMesh.subMeshCount} mats={string.Join(",", smr.sharedMaterials.Select(m => m.shader.name + "@" + m.renderQueue + (m.shader.isSupported ? "" : "!UNSUPPORTED")))} bounds={smr.bounds.size} notes={string.Join(",", pl.Notes.Distinct())}";
        }

        public static string Census()
        {
            int mesh = Resources.FindObjectsOfTypeAll<Mesh>().Count(x => x.name.StartsWith("MP:"));
            int mat = Resources.FindObjectsOfTypeAll<Material>().Count(x => x.name.StartsWith("MP:"));
            int tex = Resources.FindObjectsOfTypeAll<Texture2D>().Count(x => x.name.StartsWith("MP:"));
            int go = Resources.FindObjectsOfTypeAll<GameObject>().Count(x => x.name.StartsWith("MP:"));
            int err = Resources.FindObjectsOfTypeAll<Renderer>().Where(x => x.name != null && x.GetComponentInParent<Transform>() != null)
                .SelectMany(x => x.sharedMaterials).Count(m => m != null && m.shader != null && m.shader.name == "Hidden/InternalErrorShader");
            return $"mesh={mesh} mat={mat} tex={tex} rootGo={go} errorShaderMats={err} placed={All.Count}";
        }

        // ---------------- probe camera ----------------
        public static string Probe(float px, float py, float pz, float tx, float ty, float tz, float fov)
        {
            var go = GameObject.Find("MPProbeCam");
            if (go == null) { go = new GameObject("MPProbeCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(Camera.main); c.enabled = false; }
            var cam = go.GetComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = fov;
            go.transform.position = new Vector3(px, py, pz);
            go.transform.LookAt(new Vector3(tx, ty, tz));
            return "probe at " + go.transform.position;
        }

        // ---------------- gizmo probe ----------------
        public static int EndCam, PostRender, RenderObject;
        static Material _lineMat;
        public static Vector3 GizmoAt;
        public static bool GizmoOn;

        public sealed class Hook : MonoBehaviour
        {
            void OnPostRender() { PostRender++; }
            void OnRenderObject() { RenderObject++; }
        }

        public static string StartGizmo(float x, float y, float z, string shaderName)
        {
            GizmoAt = new Vector3(x, y, z);
            var s = FindShader(shaderName);
            if (s == null) return "shader missing " + shaderName;
            _lineMat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            _lineMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _lineMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _lineMat.SetInt("_Cull", (int)CullMode.Off);
            _lineMat.SetInt("_ZWrite", 0);
            _lineMat.SetInt("_ZTest", (int)CompareFunction.Always);
            if (!GizmoOn) RenderPipelineManager.endCameraRendering += OnEnd;
            GizmoOn = true;
            if (Camera.main.GetComponent<Hook>() == null) Camera.main.gameObject.AddComponent<Hook>();
            EndCam = PostRender = RenderObject = 0;
            return "gizmo on, shader supported=" + s.isSupported;
        }

        public static string StopGizmo()
        {
            if (GizmoOn) RenderPipelineManager.endCameraRendering -= OnEnd;
            GizmoOn = false;
            var h = Camera.main.GetComponent<Hook>();
            if (h != null) Object.Destroy(h);
            return $"endCam={EndCam} postRender={PostRender} renderObject={RenderObject}";
        }

        static void OnEnd(ScriptableRenderContext ctx, Camera cam)
        {
            EndCam++;
            if (_lineMat == null) return;
            float size = Vector3.Distance(cam.transform.position, GizmoAt) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.25f;
            _lineMat.SetPass(0);
            GL.PushMatrix();
            GL.LoadProjectionMatrix(cam.projectionMatrix);
            GL.modelview = cam.worldToCameraMatrix;
            GL.Begin(GL.LINES);
            GL.Color(Color.red); GL.Vertex(GizmoAt); GL.Vertex(GizmoAt + Vector3.right * size);
            GL.Color(Color.green); GL.Vertex(GizmoAt); GL.Vertex(GizmoAt + Vector3.up * size);
            GL.Color(Color.blue); GL.Vertex(GizmoAt); GL.Vertex(GizmoAt + Vector3.forward * size);
            GL.End();
            GL.Begin(GL.TRIANGLES);
            GL.Color(new Color(1, 1, 0, 0.5f));
            GL.Vertex(GizmoAt); GL.Vertex(GizmoAt + Vector3.right * size * 0.3f); GL.Vertex(GizmoAt + Vector3.forward * size * 0.3f);
            GL.End();
            GL.PopMatrix();
        }

        public static string ScreenOf(float x, float y, float z)
        {
            var cam = Camera.main;
            var sp = cam.WorldToScreenPoint(new Vector3(x, y, z));
            var a = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            return $"screen={sp} pixelRect={cam.pixelRect} screenSize={Screen.width}x{Screen.height} renderScale={a?.renderScale}";
        }

        // ---------------- highlight ----------------
        public static string Highlight(int index, float t)
        {
            var pl = All[index];
            foreach (var m in pl.Root.GetComponentsInChildren<Renderer>().SelectMany(x => x.sharedMaterials))
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.Lerp(Color.white, new Color(0.4f, 1f, 0.4f), t));
            return "ok";
        }

        // ---------------- asset bundle ----------------
        public static string TestBundle(string path, float x, float y, float z, float scale)
        {
            var sb = new StringBuilder();
            var sw = Stopwatch.StartNew();
            var ab = AssetBundle.LoadFromFile(path);
            if (ab == null) return "LoadFromFile null";
            sb.Append($"loadMs={sw.ElapsedMilliseconds} assets={ab.GetAllAssetNames().Length} ");
            var gos = ab.LoadAllAssets<GameObject>();
            sb.Append($"gameObjects={gos.Length} ");
            var shaders = new Dictionary<string, int>();
            GameObject inst = null;
            if (gos.Length > 0)
            {
                inst = Object.Instantiate(gos[0]);
                inst.name = "MP:bundle";
                inst.transform.position = new Vector3(x, y, z);
                inst.transform.localScale *= scale;
                foreach (var rd in inst.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in rd.sharedMaterials)
                    {
                        if (m == null) continue;
                        var k = m.shader.name + (m.shader.isSupported ? "" : "!UNSUPPORTED");
                        shaders[k] = shaders.TryGetValue(k, out var c) ? c + 1 : 1;
                    }
                var mfs = inst.GetComponentsInChildren<MeshFilter>(true);
                sb.Append($"renderers={inst.GetComponentsInChildren<Renderer>(true).Length} meshFilters={mfs.Length} readableMeshes={mfs.Count(m => m.sharedMesh != null && m.sharedMesh.isReadable)} nullMeshes={mfs.Count(m => m.sharedMesh == null)} ");
            }
            sb.Append("shaders=" + string.Join(",", shaders.Select(kv => kv.Key + "x" + kv.Value)));
            Bundles.Add(new KeyValuePair<AssetBundle, GameObject>(ab, inst));
            return sb.ToString();
        }

        public static string ConvertBundleToMyUrp()
        {
            int n = 0, fail = 0;
            foreach (var kv in Bundles)
            {
                if (kv.Value == null) continue;
                foreach (var rd in kv.Value.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in rd.sharedMaterials)
                    {
                        if (m == null) continue;
                        try { if (MaterialConverterURPProxy(m)) n++; } catch { fail++; }
                    }
            }
            return $"converted={n} fail={fail}";
        }

        static bool MaterialConverterURPProxy(Material m)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MaterialConverterURP")).First(x => x != null);
            return (bool)t.GetMethod("ChangeURPMaterial").Invoke(null, new object[] { m });
        }

        public static readonly List<KeyValuePair<AssetBundle, GameObject>> Bundles = new List<KeyValuePair<AssetBundle, GameObject>>();

        public static string UnloadBundles()
        {
            foreach (var kv in Bundles) { if (kv.Value != null) Object.Destroy(kv.Value); kv.Key.Unload(true); }
            int n = Bundles.Count; Bundles.Clear();
            return "unloaded " + n;
        }
    }
}
