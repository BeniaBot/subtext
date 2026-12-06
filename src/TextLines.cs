using System;
using System.Collections.Generic;

namespace SubtitleStudio
{
    /// <summary>**״שורת אותיות״ - האם בתמונה יש שורה של טקסט** (0.8.52, הגלאי של ״רק כשיש טקסט בווידאו״). בנימין: ״עדיף שיהיה חסר טשטוש
    /// מאשר שיהיה טשטוש מיותר״ - המשבצות של `BurnedSubs.Mask` הדליקו טשטוש ב-30% מהפריימים בלי טקסט כשהאזור עמוס (עלים, גדר, קהל).
    /// 1. **קו:** פיקסל בהיר (`Bright` ומעלה) שבתוך `R` פיקסלים מכל צד יש כהה ממנו ב-`T` - לרוחב **או** לגובה; וגם ההפך, כהה בין בהירים.
    /// 2. **רכיב בגובה של אות** (`HMin`-`HMax`, לא רחב מפי `WidthMax` מהגובה, לא מלא מעל `FillMax`).
    /// 3. **שרשרת** של `MinChain` ומעלה: גובה דומה (עד פי `HeightRatio`), אותו מרכז (`CenterTol` גובה), צמודים (רווח עד `Gap` גובה).
    /// 4. **אותיות ולא גדר:** לפחות `Mixed` מהרכיבים עם קו עומד **וגם** שוכב; לפחות `Align` מהם על הקו המשותף - הראש **או** התחתית
    ///    (ל׳ עולה, ך יורדת; ושורה שנחתכה בקצה האזור); כולם באותה בהירות (סטיית תקן עד `LumStd`). **כהה על בהיר** - רק על רקע בהיר
    ///    ואחיד (`BgMin`, ‏`BgUniform`): שם ״כהה בין בהירים״ הוא כל צל.
    ///    **ואות רחבה לפחות `MinAspect` מגובהה** (חציון בשורה): בטקסט אמיתי ב-99% מהשורות מעל 0.54 (ופריים אחד מ-407 ב-0.30 - מוותרים); גדר בהקטנה - 0.2-0.29.
    /// 5. **בשלושה גדלים** (1, חצי, רבע) - כותרת גדולה היא ״אותיות״ רק בהקטנה.
    /// האב-טיפוס והמדידה (562 פריימים מסומנים ביד): ``D:\Claude\_research\subtext-handoff\textdet`` (``det_v7.py``).</summary>
    internal static class TextLines
    {
        public static int T = 70, R = 4, HMin = 7, HMax = 70, MinChain = 5, Bright = 170;
        public static double Gap = 1.2, HeightRatio = 1.6, CenterTol = 0.3, FillMax = 0.85, WidthMax = 2.5;
        public static double Mixed = 0.5, Align = 0.8, LumStd = 9.0, DarkMixed = 0.5, DarkAlign = 0.85, BgMin = 150, BgUniform = 0.85, MinAspect = 0.35;
        static readonly int[] Scales = { 1, 2, 4 };

        struct Comp
        {
            public int X0, X1, Y0, Y1;
            public bool Mixed;
            public double Lum;
        }

        /// <summary>מאגרים לכל חוט - `VideoText.Find` בודק כמה פריימים במקביל.</summary>
        sealed class Work
        {
            public float[] Y0 = new float[0], Y = new float[0];
            public byte[] Bh = new byte[0], Dh = new byte[0], Bv = new byte[0], Dv = new byte[0], Mask = new byte[0];
            public int[] Lab = new int[0], Stack = new int[0];
            public void Need(int n)
            {
                if (Y.Length >= n) return;
                Y = new float[n]; Bh = new byte[n]; Dh = new byte[n]; Bv = new byte[n]; Dv = new byte[n];
                Mask = new byte[n]; Lab = new int[n]; Stack = new int[n];
            }
        }
        [ThreadStatic] static Work _work;

        /// <summary>האם ב-<paramref name="bgr"/> (‏<paramref name="w"/>×<paramref name="h"/>, ‏BGR) יש שורה של טקסט.</summary>
        internal static bool Has(byte[] bgr, int w, int h)
        {
            if (bgr == null || w < 16 || h < 16 || bgr.Length < w * h * 3) return false;
            Work k = _work ?? (_work = new Work());
            int n = w * h;
            if (k.Y0.Length < n) k.Y0 = new float[n];
            float[] y0 = k.Y0;
            for (int i = 0, o = 0; i < n; i++, o += 3)
                y0[i] = (float)(bgr[o + 2] * 0.299 + bgr[o + 1] * 0.587 + bgr[o] * 0.114);
            foreach (int s in Scales)
            {
                int hs = h / s, ws = w / s;
                if (hs * s < 16 * s || ws * s < 16 * s) continue;
                k.Need(ws * hs);
                float[] Y = k.Y;
                if (s == 1) Array.Copy(y0, Y, n);
                else
                {
                    float inv = 1f / (s * s);
                    for (int yy = 0; yy < hs; yy++)
                        for (int xx = 0; xx < ws; xx++)
                        {
                            float sum = 0;
                            for (int a = 0; a < s; a++)
                            {
                                int row = (yy * s + a) * w + xx * s;
                                for (int b = 0; b < s; b++) sum += y0[row + b];
                            }
                            Y[yy * ws + xx] = sum * inv;
                        }
                }
                Strokes(k, ws, hs);
                if (Lines(k, ws, hs, k.Bh, k.Bv, false) || Lines(k, ws, hs, k.Dh, k.Dv, true)) return true;
            }
            return false;
        }

        /// <summary>הקווים: לרוחב (``Bh``/``Dh``) ולגובה (``Bv``/``Dv``). קצה - הפיקסל שבקצה חוזר (כמו ``np.pad`` ‏edge).</summary>
        static void Strokes(Work k, int w, int h)
        {
            float[] Y = k.Y;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float v = Y[row + x];
                    float minL = float.MaxValue, maxL = float.MinValue, minR = float.MaxValue, maxR = float.MinValue;
                    for (int d = 1; d <= R; d++)
                    {
                        float l = Y[row + Math.Max(0, x - d)], r = Y[row + Math.Min(w - 1, x + d)];
                        if (l < minL) minL = l; if (l > maxL) maxL = l;
                        if (r < minR) minR = r; if (r > maxR) maxR = r;
                    }
                    k.Bh[row + x] = (byte)(v >= Bright && v - Math.Max(minL, minR) >= T ? 1 : 0);
                    k.Dh[row + x] = (byte)(Math.Min(maxL, maxR) - v >= T ? 1 : 0);
                }
            }
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    float v = Y[y * w + x];
                    float minU = float.MaxValue, maxU = float.MinValue, minD = float.MaxValue, maxD = float.MinValue;
                    for (int d = 1; d <= R; d++)
                    {
                        float u = Y[Math.Max(0, y - d) * w + x], dn = Y[Math.Min(h - 1, y + d) * w + x];
                        if (u < minU) minU = u; if (u > maxU) maxU = u;
                        if (dn < minD) minD = dn; if (dn > maxD) maxD = dn;
                    }
                    k.Bv[y * w + x] = (byte)(v >= Bright && v - Math.Max(minU, minD) >= T ? 1 : 0);
                    k.Dv[y * w + x] = (byte)(Math.Min(maxU, maxD) - v >= T ? 1 : 0);
                }
        }

        /// <summary>רכיבים (שכנות 8) מהקווים לרוחב ולגובה יחד, ושורה אחת שעוברת את כל התנאים = טקסט.</summary>
        static bool Lines(Work k, int w, int h, byte[] mh, byte[] mv, bool dark)
        {
            int n = w * h;
            byte[] m = k.Mask;
            int[] lab = k.Lab, st = k.Stack;
            for (int i = 0; i < n; i++) { m[i] = (byte)(mh[i] | mv[i]); lab[i] = 0; }
            List<Comp> comps = new List<Comp>();
            int next = 0;
            for (int start = 0; start < n; start++)
            {
                if (m[start] == 0 || lab[start] != 0) continue;
                next++;
                int sp = 0, cnt = 0, ch = 0, cv = 0;
                double lum = 0;
                int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
                st[sp++] = start; lab[start] = next;
                while (sp > 0)
                {
                    int p = st[--sp];
                    int px = p % w, py = p / w;
                    cnt++; lum += k.Y[p];
                    if (mh[p] != 0 && mv[p] == 0) ch++;
                    else if (mv[p] != 0 && mh[p] == 0) cv++;
                    if (px < x0) x0 = px; if (px > x1) x1 = px;
                    if (py < y0) y0 = py; if (py > y1) y1 = py;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int qy = py + dy;
                        if (qy < 0 || qy >= h) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int qx = px + dx;
                            if (qx < 0 || qx >= w || (dx == 0 && dy == 0)) continue;
                            int q = qy * w + qx;
                            if (m[q] != 0 && lab[q] == 0) { lab[q] = next; st[sp++] = q; }
                        }
                    }
                }
                int hh = y1 - y0 + 1, ww = x1 - x0 + 1;
                if (hh < HMin || hh > HMax || ww > WidthMax * hh) continue;
                if (cnt / (double)(hh * ww) > FillMax) continue;
                Comp c = new Comp();
                c.X0 = x0; c.X1 = x1 + 1; c.Y0 = y0; c.Y1 = y1 + 1;
                c.Mixed = ch >= 2 && cv >= 2;
                c.Lum = lum / cnt;
                comps.Add(c);
            }
            if (comps.Count < MinChain) return false;
            comps.Sort(delegate (Comp a, Comp b)
            {
                if (a.X0 != b.X0) return a.X0.CompareTo(b.X0);
                if (a.X1 != b.X1) return a.X1.CompareTo(b.X1);
                if (a.Y0 != b.Y0) return a.Y0.CompareTo(b.Y0);
                return a.Y1.CompareTo(b.Y1);
            });
            bool[] used = new bool[comps.Count];
            List<int> chain = new List<int>();
            for (int i = 0; i < comps.Count; i++)
            {
                if (used[i]) continue;
                Comp first = comps[i];
                int H = first.Y1 - first.Y0, right = first.X1;
                double cyc = (first.Y0 + first.Y1) / 2.0;
                chain.Clear(); chain.Add(i);
                for (int j = i + 1; j < comps.Count; j++)
                {
                    Comp c = comps[j];
                    int hj = c.Y1 - c.Y0;
                    if (c.X0 - right > Gap * H)
                    {
                        if (c.X0 - right > 3 * H) break;
                        continue;
                    }
                    if (Math.Max(hj, H) / (double)Math.Min(hj, H) > HeightRatio) continue;
                    if (Math.Abs((c.Y0 + c.Y1) / 2.0 - cyc) > CenterTol * H) continue;
                    chain.Add(j);
                    right = Math.Max(right, c.X1);
                }
                if (chain.Count < MinChain) continue;
                if (!IsTextLine(k, w, h, comps, chain, right, dark)) continue;
                return true;
            }
            return false;
        }

        static bool IsTextLine(Work k, int w, int h, List<Comp> comps, List<int> chain, int right, bool dark)
        {
            int c = chain.Count;
            double[] hs = new double[c], tops = new double[c], bots = new double[c];
            double lumSum = 0, lumSq = 0;
            int mixed = 0;
            for (int i = 0; i < c; i++)
            {
                Comp p = comps[chain[i]];
                hs[i] = p.Y1 - p.Y0; tops[i] = p.Y0; bots[i] = p.Y1;
                lumSum += p.Lum; lumSq += p.Lum * p.Lum;
                if (p.Mixed) mixed++;
            }
            double lumMean = lumSum / c, lumStd = Math.Sqrt(Math.Max(0, lumSq / c - lumMean * lumMean));
            if (lumStd > LumStd) return false;
            double[] asp = new double[c];
            for (int i = 0; i < c; i++) { Comp p = comps[chain[i]]; asp[i] = (p.X1 - p.X0) / (double)(p.Y1 - p.Y0); }
            if (Median(asp) < MinAspect) return false;
            double hm = Median(hs), mt = Median(tops), mb = Median(bots);
            int onLine = 0;
            for (int i = 0; i < c; i++)
                if (Math.Abs(tops[i] - mt) <= 0.15 * hm || Math.Abs(bots[i] - mb) <= 0.15 * hm) onLine++;
            double mix = mixed / (double)c, al = onLine / (double)c;
            if (!dark) return mix >= Mixed && al >= Align;
            if (mix < DarkMixed || al < DarkAlign) return false;
            // הרקע: מה שבמלבן של השורה (ועוד שליש גובה מסביב) ואינו קו - בהיר ואחיד
            double minTop = double.MaxValue, maxBot = 0;
            for (int i = 0; i < c; i++) { minTop = Math.Min(minTop, tops[i]); maxBot = Math.Max(maxBot, bots[i]); }
            int by0 = Math.Max(0, (int)(minTop - hm / 3)), by1 = Math.Min(h, (int)(maxBot + hm / 3));
            int bx0 = Math.Max(0, (int)(comps[chain[0]].X0 - hm / 3)), bx1 = Math.Min(w, (int)(right + hm / 3));
            List<double> bg = new List<double>();
            for (int y = by0; y < by1; y++)
                for (int x = bx0; x < bx1; x++)
                    if (k.Mask[y * w + x] == 0) bg.Add(k.Y[y * w + x]);
            if (bg.Count < 20) return false;
            double[] arr = bg.ToArray();
            double med = Median(arr);
            if (med < BgMin) return false;
            int near = 0;
            foreach (double v in arr) if (Math.Abs(v - med) <= 40) near++;
            return near / (double)arr.Length >= BgUniform;
        }

        static double Median(double[] a)
        {
            double[] s = (double[])a.Clone();
            Array.Sort(s);
            int n = s.Length;
            return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2.0;
        }
    }
}
