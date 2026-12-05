using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Text;

namespace SubtitleStudio
{
    /// <summary>**גלאי הפנים YuNet** (0.8.52; OpenCV zoo, MIT, Shiqi Yu) - רשת של 53 אלף פרמטרים, **רצה כאן בקוד שלנו**: בלי ONNX Runtime ובלי
    /// המנוע של ווינדוס (Windows ML בווינדוס 10 ישן לא מכיר את opset 11 של הרשת). כמו ב-MooviMaker של ״יוסי מחשבים״ (``FaceFinder``), שבנימין
    /// הצביע עליו. הרשת מוטמעת ב-EXE (``assets\models\yunet.bin``, ‏float32 - בדיוק המספרים של MooviMaker; נבנה ב-``build\make-yunet.py``) - כ-230KB.
    /// בה רק Conv (1x1, ‏3x3, ‏3x3 לכל ערוץ, ‏3x3 בצעד 2), ‏Relu, ‏MaxPool 2x2, ‏Resize פי 2 (הקרוב), ‏Add, ובסוף Transpose/Reshape/Sigmoid.
    /// **מופע לכל חוט** - הוא מחזיק חוצצים לפי גודל התמונה. התמונה: BGR, ‏0..255, צלע עד <see cref="Side"/>.</summary>
    internal sealed class FaceNet
    {
        internal const int Side = 640;
        /// <summary>מתחת לזה - לא פנים (כמו ב-MooviMaker).</summary>
        internal static float MinScore = 0.6f;

        internal struct Box
        {
            public float X, Y, W, H, Score;   // חלקים מהתמונה
        }

        private sealed class Node
        {
            public string Op;
            public string[] In, Out;
            public Dictionary<string, object> Attr = new Dictionary<string, object>();
            public long[] Ints(string n) { object v; return Attr.TryGetValue(n, out v) ? (long[])v : null; }
            public long Int(string n, long d) { object v; return Attr.TryGetValue(n, out v) ? (long)v : d; }
        }

        private sealed class Tensor
        {
            public float[] D;
            public int[] Dims;   // ערוצים, גובה, רוחב - או אחרי Reshape: [מספר, k]
            public int Count { get { int n = 1; foreach (int d in Dims) n *= d; return n; } }
        }

        private sealed class Model
        {
            public Dictionary<string, Tensor> Consts = new Dictionary<string, Tensor>();
            public List<Node> Nodes = new List<Node>();
            public string Input;
            public string[] Outputs;
        }

        private static Model _model;
        private static readonly object _lock = new object();

        /// <summary>הרשת מהמשאב שבתוך ה-EXE (פעם אחת לכל התוכנה).</summary>
        private static Model Load()
        {
            lock (_lock)
            {
                if (_model != null) return _model;
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("yunet.bin"))
                {
                    if (s == null) throw new InvalidOperationException("yunet.bin missing");
                    _model = Read(new BinaryReader(s));
                }
                return _model;
            }
        }

        /// <summary>הקובץ כבייטים (לבדיקות - בלי המשאב).</summary>
        internal static void LoadFrom(byte[] bytes)
        {
            lock (_lock) { _model = Read(new BinaryReader(new MemoryStream(bytes))); }
        }

        private static string Str(BinaryReader r) { int n = r.ReadInt32(); return Encoding.UTF8.GetString(r.ReadBytes(n)); }

        private static Model Read(BinaryReader r)
        {
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "SYUN" || r.ReadInt32() != 1) throw new InvalidDataException("yunet.bin");
            Model m = new Model();
            int nt = r.ReadInt32();
            for (int t = 0; t < nt; t++)
            {
                string name = Str(r);
                int nd = r.ReadInt32();
                int[] dims = new int[nd];
                for (int k = 0; k < nd; k++) dims[k] = r.ReadInt32();
                int kind = r.ReadInt32(), count = r.ReadInt32();
                float[] d = new float[count];
                if (kind == 2) for (int k = 0; k < count; k++) d[k] = r.ReadInt64();
                else if (kind == 3) for (int k = 0; k < count; k++) d[k] = r.ReadSingle();
                else for (int k = 0; k < count; k++) d[k] = Half(r.ReadUInt16());
                Tensor x = new Tensor(); x.D = d; x.Dims = dims;
                m.Consts[name] = x;
            }
            int nn = r.ReadInt32();
            for (int i = 0; i < nn; i++)
            {
                Node n = new Node();
                n.Op = Str(r);
                n.In = new string[r.ReadInt32()]; for (int k = 0; k < n.In.Length; k++) n.In[k] = Str(r);
                n.Out = new string[r.ReadInt32()]; for (int k = 0; k < n.Out.Length; k++) n.Out[k] = Str(r);
                int na = r.ReadInt32();
                for (int k = 0; k < na; k++)
                {
                    string an = Str(r);
                    byte kind = r.ReadByte();
                    if (kind == 0) n.Attr[an] = r.ReadInt64();
                    else if (kind == 1) { long[] v = new long[r.ReadInt32()]; for (int j = 0; j < v.Length; j++) v[j] = r.ReadInt64(); n.Attr[an] = v; }
                    else if (kind == 2) n.Attr[an] = r.ReadSingle();
                    else n.Attr[an] = Str(r);
                }
                m.Nodes.Add(n);
            }
            m.Input = Str(r);
            m.Outputs = new string[r.ReadInt32()];
            for (int k = 0; k < m.Outputs.Length; k++) m.Outputs[k] = Str(r);
            return m;
        }

        /// <summary>float16 ← float32.</summary>
        private static float Half(ushort h)
        {
            int sign = (h >> 15) & 1, exp = (h >> 10) & 0x1f, man = h & 0x3ff;
            float v;
            if (exp == 0) v = man * (1f / (1 << 24));                         // תת-נורמלי
            else if (exp == 31) v = man == 0 ? float.PositiveInfinity : float.NaN;
            else v = (float)((1 + man / 1024.0) * Math.Pow(2, exp - 15));
            return sign == 1 ? -v : v;
        }

        // ---- הרצה ----

        private readonly Model _m;
        /// <summary>מערכים פנויים לפי האורך: טנזור חוזר לכאן אחרי הצומת האחרון שקורא אותו (``_lastUse``), והבא באותו גודל לוקח אותו.
        /// כך חי בכל רגע רק מה שעוד נחוץ (עד כאן כל טנזור החזיק מערך משלו - עשרות מגה לכל חוט), ובלי זבל לכל פריים.</summary>
        private readonly Dictionary<int, Stack<float[]>> _pool = new Dictionary<int, Stack<float[]>>();
        /// <summary>לכל טנזור - מספר הצומת האחרון שקורא אותו; פלטי הרשת - אף פעם (הם נקראים אחרי ההרצה, וחוזרים בהרצה הבאה).</summary>
        private readonly Dictionary<string, int> _lastUse = new Dictionary<string, int>();
        private readonly List<Tensor> _held = new List<Tensor>();

        internal FaceNet()
        {
            _m = Load();
            for (int i = 0; i < _m.Nodes.Count; i++) foreach (string s in _m.Nodes[i].In) _lastUse[s] = i;
            foreach (string s in _m.Outputs) _lastUse[s] = int.MaxValue;
        }

        /// <summary>יש רשת בתוך ה-EXE.</summary>
        internal static bool Ready()
        {
            try { return Load() != null; } catch { return false; }
        }

        private Tensor Buf(string name, params int[] dims)
        {
            int n = 1; foreach (int d in dims) n *= d;
            Stack<float[]> s;
            Tensor t = new Tensor();
            t.D = _pool.TryGetValue(n, out s) && s.Count > 0 ? s.Pop() : new float[n];
            t.Dims = dims;
            return t;
        }

        private void Give(Tensor t)
        {
            Stack<float[]> s;
            if (!_pool.TryGetValue(t.D.Length, out s)) { s = new Stack<float[]>(); _pool[t.D.Length] = s; }
            s.Push(t.D);
        }

        /// <summary>הפנים בתמונה <paramref name="bgr"/> (BGR24, ‏<paramref name="w"/>×<paramref name="h"/>, צלע ארוכה עד <see cref="Side"/>).
        /// התיבות - חלקים מהתמונה, אחת לכל פנים (הטובה מבין החופפות).</summary>
        internal List<Box> Detect(byte[] bgr, int w, int h)
        {
            Dictionary<string, Tensor> raw = Run(bgr, w, h);
            int pw = (w + 31) / 32 * 32, ph = (h + 31) / 32 * 32;
            List<Box> found = new List<Box>();
            int[] strides = { 8, 16, 32 };
            foreach (int st in strides)
            {
                Tensor cls = raw["cls_" + st], obj = raw["obj_" + st], box = raw["bbox_" + st];
                int cols = pw / st, count = cols * (ph / st);
                for (int k = 0; k < count; k++)
                {
                    float c = Math.Max(0, Math.Min(1, cls.D[k])), o = Math.Max(0, Math.Min(1, obj.D[k]));
                    float score = (float)Math.Sqrt(c * o);
                    if (score < MinScore) continue;
                    int row = k / cols, col = k % cols;
                    double cx = (col + box.D[k * 4]) * st, cy = (row + box.D[k * 4 + 1]) * st;
                    double bw = Math.Exp(box.D[k * 4 + 2]) * st, bh = Math.Exp(box.D[k * 4 + 3]) * st;
                    Box b; b.X = (float)((cx - bw / 2) / w); b.Y = (float)((cy - bh / 2) / h);
                    b.W = (float)(bw / w); b.H = (float)(bh / h); b.Score = score;
                    found.Add(b);
                }
            }
            found.Sort(delegate (Box a, Box b) { return b.Score.CompareTo(a.Score); });
            List<Box> kept = new List<Box>();
            foreach (Box f in found)
            {
                bool clash = false;
                foreach (Box k in kept) if (IoU(k, f) >= 0.3f) { clash = true; break; }
                if (!clash && f.X + f.W > 0 && f.Y + f.H > 0 && f.X < 1 && f.Y < 1) kept.Add(f);
            }
            return kept;
        }

        internal static float IoU(Box a, Box b)
        {
            float x = Math.Max(0, Math.Min(a.X + a.W, b.X + b.W) - Math.Max(a.X, b.X));
            float y = Math.Max(0, Math.Min(a.Y + a.H, b.Y + b.H) - Math.Max(a.Y, b.Y));
            float both = x * y, either = a.W * a.H + b.W * b.H - both;
            return either <= 0 ? 0 : both / either;
        }

        /// <summary>כל הרשת: הקלט מרופד באפסים לכפולה של 32 (שם הכלל הקטן ביותר של הרשת). מחזיר את כל הטנזורים בשמם.</summary>
        private Dictionary<string, Tensor> Run(byte[] bgr, int w, int h)
        {
            int pw = (w + 31) / 32 * 32, ph = (h + 31) / 32 * 32;
            foreach (Tensor old in _held) Give(old);
            _held.Clear();
            Dictionary<string, Tensor> t = new Dictionary<string, Tensor>();
            Tensor input = Buf(_m.Input, 3, ph, pw);
            Array.Clear(input.D, 0, input.D.Length);
            int plane = ph * pw;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 3, o = y * pw + x;
                    input.D[o] = bgr[i]; input.D[plane + o] = bgr[i + 1]; input.D[2 * plane + o] = bgr[i + 2];
                }
            t[_m.Input] = input;
            for (int i = 0; i < _m.Nodes.Count; i++)
            {
                Node n = _m.Nodes[i];
                if (i > 0) Release(t, _m.Nodes[i - 1], i - 1);
                Tensor a = Get(t, n.In[0]);
                switch (n.Op)
                {
                    case "Conv": t[n.Out[0]] = Conv(n, a, Get(t, n.In[1]), n.In.Length > 2 ? Get(t, n.In[2]) : null); break;
                    case "Relu":
                        {
                            Tensor r = Buf(n.Out[0], a.Dims);
                            for (int k = 0; k < r.D.Length; k++) { float v = a.D[k]; r.D[k] = v > 0 ? v : 0; }
                            t[n.Out[0]] = r; break;
                        }
                    case "Add":
                        {
                            Tensor b = Get(t, n.In[1]), r = Buf(n.Out[0], a.Dims);
                            for (int k = 0; k < r.D.Length; k++) r.D[k] = a.D[k] + b.D[k];
                            t[n.Out[0]] = r; break;
                        }
                    case "MaxPool": t[n.Out[0]] = Pool(n, a); break;
                    case "Resize": t[n.Out[0]] = Up2(n, a); break;
                    case "Transpose":
                        {
                            // [C, H, W] ← [H, W, C] (perm 0,2,3,1)
                            int c = a.Dims[0], hh = a.Dims[1], ww = a.Dims[2];
                            Tensor r = Buf(n.Out[0], hh * ww, c);
                            for (int ch = 0; ch < c; ch++)
                                for (int p = 0; p < hh * ww; p++) r.D[p * c + ch] = a.D[ch * hh * ww + p];
                            t[n.Out[0]] = r; break;
                        }
                    case "Reshape":
                        {
                            // [H*W, C] כבר בסדר של [1, -1, k] - עותק ולא אותו מערך, כדי שכל מערך יחזור למאגר פעם אחת בדיוק
                            Tensor r = Buf(n.Out[0], a.Dims);
                            Array.Copy(a.D, r.D, r.D.Length);
                            t[n.Out[0]] = r; break;
                        }
                    case "Sigmoid":
                        {
                            Tensor r = Buf(n.Out[0], a.Dims);
                            for (int k = 0; k < r.D.Length; k++) r.D[k] = (float)(1 / (1 + Math.Exp(-a.D[k])));
                            t[n.Out[0]] = r; break;
                        }
                    default: throw new NotSupportedException(n.Op);
                }
            }
            if (_m.Nodes.Count > 0) Release(t, _m.Nodes[_m.Nodes.Count - 1], _m.Nodes.Count - 1);
            // מה שנשאר: פלטי הרשת - עד ההרצה הבאה; טנזור שאף אחד לא קרא - חוזר עכשיו
            Dictionary<string, Tensor> outs = new Dictionary<string, Tensor>();
            foreach (KeyValuePair<string, Tensor> kv in t)
            {
                if (Array.IndexOf(_m.Outputs, kv.Key) >= 0) { outs[kv.Key] = kv.Value; _held.Add(kv.Value); }
                else Give(kv.Value);
            }
            return outs;
        }

        /// <summary>אחרי צומת <paramref name="i"/>: כל קלט שזה היה הקורא האחרון שלו - חוזר למאגר.</summary>
        private void Release(Dictionary<string, Tensor> t, Node n, int i)
        {
            foreach (string s in n.In)
            {
                Tensor x;
                int last;
                if (_lastUse.TryGetValue(s, out last) && last == i && t.TryGetValue(s, out x)) { Give(x); t.Remove(s); }
            }
        }

        private Tensor Get(Dictionary<string, Tensor> t, string name)
        {
            Tensor x;
            if (t.TryGetValue(name, out x)) return x;
            if (_m.Consts.TryGetValue(name, out x)) return x;
            throw new KeyNotFoundException(name);
        }

        /// <summary>קונבולוציה. שלושת הסוגים שעושים כמעט את כל העבודה (נמדד ב-640x384: ‏1x1 - 69%, ‏3x3 לכל ערוץ - 18%,
        /// ‏3x3 בצעד 2 בכניסה - 13%) רצים בארבעה מספרים בבת אחת (<see cref="Vector4"/> - ה-JIT של ‎.NET 4.8 בגרסת 64 ביט הופך אותו
        /// לפקודת SSE אחת); השאר - הלולאה הכללית. אותן פעולות חשבון באותו סדר לכל פיקסל - התוצאה כמו בכללית.</summary>
        private Tensor Conv(Node n, Tensor x, Tensor wt, Tensor bias)
        {
            int ci = x.Dims[0], hh = x.Dims[1], ww = x.Dims[2];
            int co = wt.Dims[0], cpg = wt.Dims[1], kh = wt.Dims[2], kw = wt.Dims[3];
            long[] st = n.Ints("strides"), pads = n.Ints("pads");
            int s = st != null ? (int)st[0] : 1, pad = pads != null ? (int)pads[0] : 0;
            int group = (int)n.Int("group", 1);
            int oh = (hh + 2 * pad - kh) / s + 1, ow = (ww + 2 * pad - kw) / s + 1;
            Tensor o = Buf(n.Out[0], co, oh, ow);
            float[] bd = bias != null ? bias.D : new float[co];
            if (kh == 1 && kw == 1 && s == 1 && pad == 0 && group == 1)
                Conv1x1(x.D, ci, hh * ww, wt.D, bd, o.D, co);
            else if (kh == 3 && kw == 3 && s == 1 && pad == 1 && group == ci && co == ci && cpg == 1)
                Depthwise3(x.D, ci, hh, ww, wt.D, bd, o.D);
            else if (kh == 3 && kw == 3 && pad == 1 && group == 1)
                Conv3(x.D, ci, hh, ww, wt.D, bd, o.D, co, s, oh, ow);
            else
                ConvAny(x, wt, bd, o, s, pad, group, oh, ow);
            return o;
        }

        /// <summary>1x1: ארבעה ערוצי פלט על ארבעה פיקסלים, הסכום ברגיסטרים לאורך כל ערוצי הקלט; אריח של פיקסלים כדי שהקלט יישאר במטמון.</summary>
        private static unsafe void Conv1x1(float[] xd, int ci, int plane, float[] wd, float[] bd, float[] od, int co)
        {
            const int Tile = 256;
            fixed (float* X = xd, W = wd, O = od, B = bd)
            {
                for (int p0 = 0; p0 < plane; p0 += Tile)
                {
                    int p1 = Math.Min(plane, p0 + Tile), p4 = p0 + (p1 - p0) / 4 * 4;
                    int oc = 0;
                    for (; oc + 4 <= co; oc += 4)
                    {
                        float* w0 = W + oc * ci, w1 = w0 + ci, w2 = w1 + ci, w3 = w2 + ci;
                        float* o0 = O + oc * plane, o1 = o0 + plane, o2 = o1 + plane, o3 = o2 + plane;
                        Vector4 b0 = new Vector4(B[oc]), b1 = new Vector4(B[oc + 1]), b2 = new Vector4(B[oc + 2]), b3 = new Vector4(B[oc + 3]);
                        for (int p = p0; p < p4; p += 4)
                        {
                            Vector4 a0 = b0, a1 = b1, a2 = b2, a3 = b3;
                            float* xp = X + p;
                            for (int ic = 0; ic < ci; ic++, xp += plane)
                            {
                                Vector4 v = *(Vector4*)xp;
                                a0 += v * w0[ic]; a1 += v * w1[ic]; a2 += v * w2[ic]; a3 += v * w3[ic];
                            }
                            *(Vector4*)(o0 + p) = a0; *(Vector4*)(o1 + p) = a1; *(Vector4*)(o2 + p) = a2; *(Vector4*)(o3 + p) = a3;
                        }
                        for (int p = p4; p < p1; p++)
                        {
                            float a0 = B[oc], a1 = B[oc + 1], a2 = B[oc + 2], a3 = B[oc + 3];
                            float* xp = X + p;
                            for (int ic = 0; ic < ci; ic++, xp += plane) { float v = *xp; a0 += v * w0[ic]; a1 += v * w1[ic]; a2 += v * w2[ic]; a3 += v * w3[ic]; }
                            o0[p] = a0; o1[p] = a1; o2[p] = a2; o3[p] = a3;
                        }
                    }
                    for (; oc < co; oc++)
                    {
                        float* w0 = W + oc * ci, o0 = O + oc * plane;
                        Vector4 b0 = new Vector4(B[oc]);
                        for (int p = p0; p < p4; p += 4)
                        {
                            Vector4 a0 = b0;
                            float* xp = X + p;
                            for (int ic = 0; ic < ci; ic++, xp += plane) a0 += *(Vector4*)xp * w0[ic];
                            *(Vector4*)(o0 + p) = a0;
                        }
                        for (int p = p4; p < p1; p++)
                        {
                            float a0 = B[oc];
                            float* xp = X + p;
                            for (int ic = 0; ic < ci; ic++, xp += plane) a0 += *xp * w0[ic];
                            o0[p] = a0;
                        }
                    }
                }
            }
        }

        /// <summary>3x3 לכל ערוץ, צעד 1, ריפוד 1: שורה של פלט מקבלת שלוש שורות קלט, ארבעה פיקסלים בכל צעד; הקצוות בנפרד.</summary>
        private static unsafe void Depthwise3(float[] xd, int c, int hh, int ww, float[] wd, float[] bd, float[] od)
        {
            int plane = hh * ww;
            fixed (float* X = xd, W = wd, O = od)
            {
                for (int ch = 0; ch < c; ch++)
                {
                    float* xin = X + ch * plane, outp = O + ch * plane, k = W + ch * 9;
                    float b = bd[ch];
                    for (int y = 0; y < hh; y++)
                    {
                        float* orow = outp + y * ww;
                        for (int xx = 0; xx < ww; xx++) orow[xx] = b;
                        for (int ky = 0; ky < 3; ky++)
                        {
                            int iy = y + ky - 1;
                            if (iy < 0 || iy >= hh) continue;
                            float* r = xin + iy * ww;
                            float wl = k[ky * 3], wm = k[ky * 3 + 1], wr = k[ky * 3 + 2];
                            if (ww == 1) { orow[0] += wm * r[0]; continue; }
                            orow[0] += wm * r[0] + wr * r[1];
                            int xx2 = 1;
                            for (; xx2 + 4 <= ww - 1; xx2 += 4)
                                *(Vector4*)(orow + xx2) += *(Vector4*)(r + xx2 - 1) * wl + *(Vector4*)(r + xx2) * wm + *(Vector4*)(r + xx2 + 1) * wr;
                            for (; xx2 < ww - 1; xx2++) orow[xx2] += wl * r[xx2 - 1] + wm * r[xx2] + wr * r[xx2 + 1];
                            orow[ww - 1] += wl * r[ww - 2] + wm * r[ww - 1];
                        }
                    }
                }
            }
        }

        /// <summary>3x3 מלא (כל ערוצי הקלט), צעד 1 או 2, ריפוד 1: לכל שורת פלט ולכל אחד מ-9 המקומות בגרעין - שורת הקלט
        /// המתאימה נאספת פעם אחת לחוצץ רציף (צעד 2 = כל פיקסל שני, אפס מחוץ לתמונה), ואז נכנסת לכל ערוצי הפלט.</summary>
        private unsafe void Conv3(float[] xd, int ci, int hh, int ww, float[] wd, float[] bd, float[] od, int co, int s, int oh, int ow)
        {
            if (_row == null || _row.Length < ow + 4) _row = new float[ow + 4];
            int iplane = hh * ww, oplane = oh * ow, ow4 = ow / 4 * 4;
            fixed (float* X = xd, W = wd, O = od, R = _row)
            {
                for (int oy = 0; oy < oh; oy++)
                {
                    for (int oc = 0; oc < co; oc++)
                    {
                        float* orow = O + oc * oplane + oy * ow;
                        for (int xx = 0; xx < ow; xx++) orow[xx] = bd[oc];
                    }
                    for (int ic = 0; ic < ci; ic++)
                        for (int ky = 0; ky < 3; ky++)
                        {
                            int iy = oy * s + ky - 1;
                            if (iy < 0 || iy >= hh) continue;
                            float* irow = X + ic * iplane + iy * ww;
                            for (int kx = 0; kx < 3; kx++)
                            {
                                for (int xx = 0; xx < ow; xx++)
                                {
                                    int ix = xx * s + kx - 1;
                                    R[xx] = ix >= 0 && ix < ww ? irow[ix] : 0;
                                }
                                for (int oc = 0; oc < co; oc++)
                                {
                                    float wv = W[((oc * ci + ic) * 3 + ky) * 3 + kx];
                                    float* orow = O + oc * oplane + oy * ow;
                                    int xx = 0;
                                    for (; xx < ow4; xx += 4) *(Vector4*)(orow + xx) += *(Vector4*)(R + xx) * wv;
                                    for (; xx < ow; xx++) orow[xx] += R[xx] * wv;
                                }
                            }
                        }
                }
            }
        }

        private float[] _row;

        /// <summary>כל קונבולוציה אחרת (לא קיימת ב-YuNet היום - רשת אחרת עדיין תרוץ, לאט).</summary>
        private static void ConvAny(Tensor x, Tensor wt, float[] bd, Tensor o, int s, int pad, int group, int oh, int ow)
        {
            int ci = x.Dims[0], hh = x.Dims[1], ww = x.Dims[2];
            int co = wt.Dims[0], cpg = wt.Dims[1], kh = wt.Dims[2], kw = wt.Dims[3];
            float[] od = o.D, xd = x.D, wd = wt.D;
            int oplane = oh * ow, iplane = hh * ww, opg = co / group;
            for (int oc = 0; oc < co; oc++)
            {
                int obase = oc * oplane;
                float b = bd[oc];
                for (int p = 0; p < oplane; p++) od[obase + p] = b;
                int g = oc / opg;
                for (int k = 0; k < cpg; k++)
                {
                    int ic = g * cpg + k, ibase = ic * iplane;
                    if (kh == 1 && kw == 1 && s == 1)
                    {
                        float wv = wd[oc * cpg + k];
                        for (int p = 0; p < oplane; p++) od[obase + p] += wv * xd[ibase + p];
                        continue;
                    }
                    for (int ky = 0; ky < kh; ky++)
                        for (int kx = 0; kx < kw; kx++)
                        {
                            float wv = wd[((oc * cpg + k) * kh + ky) * kw + kx];
                            if (wv == 0) continue;
                            int dy = ky - pad, dx = kx - pad;
                            // השורות והעמודות של הפלט שהקלט שלהן בתוך התמונה
                            int y0 = Math.Max(0, (-dy + s - 1) / s), y1 = Math.Min(oh, (hh - 1 - dy) / s + 1);
                            int x0 = Math.Max(0, (-dx + s - 1) / s), x1 = Math.Min(ow, (ww - 1 - dx) / s + 1);
                            for (int y = y0; y < y1; y++)
                            {
                                int orow = obase + y * ow, irow = ibase + (y * s + dy) * ww + dx;
                                if (s == 1) for (int xx = x0; xx < x1; xx++) od[orow + xx] += wv * xd[irow + xx];
                                else for (int xx = x0; xx < x1; xx++) od[orow + xx] += wv * xd[irow + xx * s];
                            }
                        }
                }
            }
        }

        private Tensor Pool(Node n, Tensor x)
        {
            int c = x.Dims[0], hh = x.Dims[1], ww = x.Dims[2], oh = hh / 2, ow = ww / 2;
            Tensor o = Buf(n.Out[0], c, oh, ow);
            for (int ch = 0; ch < c; ch++)
                for (int y = 0; y < oh; y++)
                    for (int xx = 0; xx < ow; xx++)
                    {
                        int i = ch * hh * ww + 2 * y * ww + 2 * xx;
                        o.D[(ch * oh + y) * ow + xx] = Math.Max(Math.Max(x.D[i], x.D[i + 1]), Math.Max(x.D[i + ww], x.D[i + ww + 1]));
                    }
            return o;
        }

        /// <summary>Resize פי 2, הקרוב (asymmetric, floor) - כל פיקסל לארבעה.</summary>
        private Tensor Up2(Node n, Tensor x)
        {
            int c = x.Dims[0], hh = x.Dims[1], ww = x.Dims[2], oh = hh * 2, ow = ww * 2;
            Tensor o = Buf(n.Out[0], c, oh, ow);
            for (int ch = 0; ch < c; ch++)
                for (int y = 0; y < oh; y++)
                {
                    int irow = (ch * hh + y / 2) * ww, orow = (ch * oh + y) * ow;
                    for (int xx = 0; xx < ow; xx++) o.D[orow + xx] = x.D[irow + xx / 2];
                }
            return o;
        }
    }
}
