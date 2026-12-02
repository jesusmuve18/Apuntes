using System;
using System.Collections.Generic;
using System.Text;

namespace Totem
{
    /// <summary>
    /// Codificador QR propio (modo byte, corrección de errores M, versiones 1 a 10).
    /// Sirve para textos cortos como la ruta que se manda al móvil, sin librerías externas.
    /// </summary>
    public static class QrEncoder
    {
        // Codewords de corrección por bloque y grupos (bloques, datos por bloque) para el nivel M.
        private static readonly int[] EcPerBlock = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
        private static readonly int[][] Groups =
        {
            null,
            new[] { 1, 16 },
            new[] { 1, 28 },
            new[] { 1, 44 },
            new[] { 2, 32 },
            new[] { 2, 43 },
            new[] { 4, 27 },
            new[] { 4, 31 },
            new[] { 2, 38, 2, 39 },
            new[] { 3, 36, 2, 37 },
            new[] { 4, 43, 1, 44 },
        };
        private static readonly int[][] Align =
        {
            null,
            new int[0],
            new[] { 6, 18 },
            new[] { 6, 22 },
            new[] { 6, 26 },
            new[] { 6, 30 },
            new[] { 6, 34 },
            new[] { 6, 22, 38 },
            new[] { 6, 24, 42 },
            new[] { 6, 26, 46 },
            new[] { 6, 28, 50 },
        };
        private static readonly int[] Remainder = { 0, 0, 7, 7, 7, 7, 7, 0, 0, 0, 0 };

        private static readonly int[] Exp = new int[512];
        private static readonly int[] Log = new int[256];

        static QrEncoder()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                Exp[i] = x;
                Log[x] = i;
                x <<= 1;
                if ((x & 0x100) != 0) x ^= 0x11D;
            }
            for (int i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
        }

        /// <summary>Devuelve la matriz del QR: <c>true</c> = módulo oscuro, indexada [fila, columna].</summary>
        public static bool[,] Encode(string text)
        {
            int mask;
            int version;
            return Encode(text, -1, out mask, out version);
        }

        public static bool[,] Encode(string text, int forcedMask, out int mask, out int version)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            version = ChooseVersion(data.Length);
            int size = 17 + 4 * version;
            bool[,] m = new bool[size, size];
            bool[,] fn = new bool[size, size];

            DrawFunctionPatterns(m, fn, version, size);

            List<int> codewords = EncodeCodewords(data, version);
            List<bool> bits = new List<bool>();
            foreach (int cw in codewords)
                for (int i = 7; i >= 0; i--) bits.Add(((cw >> i) & 1) == 1);
            for (int i = 0; i < Remainder[version]; i++) bits.Add(false);

            int idx = 0;
            bool upward = true;
            for (int col = size - 1; col > 0; col -= 2)
            {
                if (col == 6) col--;
                for (int k = 0; k < size; k++)
                {
                    int r = upward ? size - 1 - k : k;
                    for (int c = col; c >= col - 1; c--)
                    {
                        if (fn[r, c]) continue;
                        m[r, c] = idx < bits.Count && bits[idx];
                        idx++;
                    }
                }
                upward = !upward;
            }

            if (forcedMask >= 0)
            {
                mask = forcedMask;
            }
            else
            {
                mask = 0;
                int best = int.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    int p = Penalty(ApplyMask(m, fn, size, k));
                    if (p < best)
                    {
                        best = p;
                        mask = k;
                    }
                }
            }
            return ApplyMask(m, fn, size, mask);
        }

        private static int DataCapacity(int v)
        {
            int[] g = Groups[v];
            int total = 0;
            for (int i = 0; i < g.Length; i += 2) total += g[i] * g[i + 1];
            return total;
        }

        private static int ChooseVersion(int byteCount)
        {
            for (int v = 1; v <= 10; v++)
                if (byteCount + 2 <= DataCapacity(v)) return v;
            throw new ArgumentException("Texto demasiado largo para el QR");
        }

        private static int Mul(int a, int b)
        {
            if (a == 0 || b == 0) return 0;
            return Exp[Log[a] + Log[b]];
        }

        private static int[] Generator(int n)
        {
            int[] g = { 1 };
            for (int i = 0; i < n; i++)
            {
                int[] ng = new int[g.Length + 1];
                for (int j = 0; j < g.Length; j++)
                {
                    ng[j] ^= g[j];
                    ng[j + 1] ^= Mul(g[j], Exp[i]);
                }
                g = ng;
            }
            return g;
        }

        private static int[] RsRemainder(List<int> data, int n)
        {
            int[] gen = Generator(n);
            int[] res = new int[n];
            foreach (int d in data)
            {
                int factor = d ^ res[0];
                Array.Copy(res, 1, res, 0, n - 1);
                res[n - 1] = 0;
                for (int i = 0; i < n; i++) res[i] ^= Mul(gen[i + 1], factor);
            }
            return res;
        }

        private static List<int> EncodeCodewords(byte[] data, int v)
        {
            List<bool> bits = new List<bool>();
            Action<int, int> put = (val, n) =>
            {
                for (int i = n - 1; i >= 0; i--) bits.Add(((val >> i) & 1) == 1);
            };
            put(4, 4);
            put(data.Length, v < 10 ? 8 : 16);
            foreach (byte b in data) put(b, 8);
            int cap = DataCapacity(v) * 8;
            put(0, Math.Min(4, cap - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);

            List<int> cws = new List<int>();
            for (int i = 0; i < bits.Count; i += 8)
            {
                int val = 0;
                for (int j = 0; j < 8; j++) val = (val << 1) | (bits[i + j] ? 1 : 0);
                cws.Add(val);
            }
            for (int i = 0; cws.Count < DataCapacity(v); i++) cws.Add(i % 2 == 0 ? 0xEC : 0x11);

            int ec = EcPerBlock[v];
            int[] g = Groups[v];
            List<List<int>> blocks = new List<List<int>>();
            int pos = 0;
            for (int gi = 0; gi < g.Length; gi += 2)
            {
                for (int c = 0; c < g[gi]; c++)
                {
                    blocks.Add(cws.GetRange(pos, g[gi + 1]));
                    pos += g[gi + 1];
                }
            }
            List<int[]> ecs = new List<int[]>();
            int maxLen = 0;
            foreach (List<int> b in blocks)
            {
                ecs.Add(RsRemainder(b, ec));
                maxLen = Math.Max(maxLen, b.Count);
            }

            List<int> result = new List<int>();
            for (int i = 0; i < maxLen; i++)
                foreach (List<int> b in blocks)
                    if (i < b.Count) result.Add(b[i]);
            for (int i = 0; i < ec; i++)
                foreach (int[] e in ecs) result.Add(e[i]);
            return result;
        }

        private static int FormatBits(int mask)
        {
            int data = mask; // Nivel M = 00.
            int v = data << 10;
            for (int i = 14; i >= 10; i--)
                if ((v & (1 << i)) != 0) v ^= 0x537 << (i - 10);
            return ((data << 10) | v) ^ 0x5412;
        }

        private static int VersionBits(int version)
        {
            int d = version << 12;
            for (int i = 17; i >= 12; i--)
                if ((d & (1 << i)) != 0) d ^= 0x1F25 << (i - 12);
            return (version << 12) | d;
        }

        private static void Set(bool[,] m, bool[,] fn, int r, int c, bool dark)
        {
            m[r, c] = dark;
            fn[r, c] = true;
        }

        private static void DrawFunctionPatterns(bool[,] m, bool[,] fn, int version, int size)
        {
            DrawFinder(m, fn, 0, 0, size);
            DrawFinder(m, fn, 0, size - 7, size);
            DrawFinder(m, fn, size - 7, 0, size);
            for (int i = 8; i < size - 8; i++)
            {
                Set(m, fn, 6, i, i % 2 == 0);
                Set(m, fn, i, 6, i % 2 == 0);
            }
            int[] a = Align[version];
            foreach (int r in a)
            {
                foreach (int c in a)
                {
                    if (fn[r, c]) continue;
                    for (int dr = -2; dr <= 2; dr++)
                        for (int dc = -2; dc <= 2; dc++)
                            Set(m, fn, r + dr, c + dc, Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1);
                }
            }
            // Zonas reservadas para el formato y el módulo oscuro.
            for (int i = 0; i < 9; i++)
            {
                if (!fn[8, i]) Set(m, fn, 8, i, false);
                if (!fn[i, 8]) Set(m, fn, i, 8, false);
            }
            for (int i = 0; i < 8; i++)
            {
                Set(m, fn, 8, size - 1 - i, false);
                Set(m, fn, size - 1 - i, 8, false);
            }
            Set(m, fn, size - 8, 8, true);
            if (version >= 7)
            {
                int vb = VersionBits(version);
                for (int i = 0; i < 18; i++)
                {
                    bool bit = ((vb >> i) & 1) == 1;
                    int r = i / 3;
                    int c = size - 11 + i % 3;
                    Set(m, fn, r, c, bit);
                    Set(m, fn, c, r, bit);
                }
            }
        }

        private static void DrawFinder(bool[,] m, bool[,] fn, int r0, int c0, int size)
        {
            for (int r = -1; r < 8; r++)
            {
                for (int c = -1; c < 8; c++)
                {
                    int rr = r0 + r;
                    int cc = c0 + c;
                    if (rr < 0 || rr >= size || cc < 0 || cc >= size) continue;
                    bool inside = r >= 0 && r <= 6 && c >= 0 && c <= 6;
                    bool dark = inside && (r == 0 || r == 6 || c == 0 || c == 6 || (r >= 2 && r <= 4 && c >= 2 && c <= 4));
                    Set(m, fn, rr, cc, dark);
                }
            }
        }

        private static bool MaskCondition(int k, int r, int c)
        {
            switch (k)
            {
                case 0: return (r + c) % 2 == 0;
                case 1: return r % 2 == 0;
                case 2: return c % 3 == 0;
                case 3: return (r + c) % 3 == 0;
                case 4: return (r / 2 + c / 3) % 2 == 0;
                case 5: return (r * c) % 2 + (r * c) % 3 == 0;
                case 6: return ((r * c) % 2 + (r * c) % 3) % 2 == 0;
                default: return ((r + c) % 2 + (r * c) % 3) % 2 == 0;
            }
        }

        private static bool[,] ApplyMask(bool[,] m, bool[,] fn, int size, int k)
        {
            bool[,] o = (bool[,])m.Clone();
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (!fn[r, c] && MaskCondition(k, r, c)) o[r, c] = !o[r, c];

            int fb = FormatBits(k);
            Func<int, bool> bit = i => ((fb >> i) & 1) == 1;
            // Copia junto al buscador de arriba a la izquierda.
            for (int i = 0; i < 6; i++) o[i, 8] = bit(i);
            o[7, 8] = bit(6);
            o[8, 8] = bit(7);
            o[8, 7] = bit(8);
            for (int i = 9; i < 15; i++) o[8, 14 - i] = bit(i);
            // Copia repartida entre los otros dos buscadores.
            for (int i = 0; i < 8; i++) o[8, size - 1 - i] = bit(i);
            for (int i = 8; i < 15; i++) o[size - 15 + i, 8] = bit(i);
            o[size - 8, 8] = true;
            return o;
        }

        private static int Penalty(bool[,] m)
        {
            int size = m.GetLength(0);
            int p = 0;
            bool[] line = new bool[size];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int a = 0; a < size; a++)
                {
                    for (int b = 0; b < size; b++) line[b] = pass == 0 ? m[a, b] : m[b, a];
                    int run = 1;
                    for (int i = 1; i < size; i++)
                    {
                        if (line[i] == line[i - 1])
                        {
                            run++;
                        }
                        else
                        {
                            if (run >= 5) p += run - 2;
                            run = 1;
                        }
                    }
                    if (run >= 5) p += run - 2;

                    for (int i = 0; i + 6 < size; i++)
                    {
                        if (line[i] && !line[i + 1] && line[i + 2] && line[i + 3] && line[i + 4] && !line[i + 5] && line[i + 6])
                        {
                            bool before = i >= 4 && !line[i - 1] && !line[i - 2] && !line[i - 3] && !line[i - 4];
                            bool after = i + 10 < size && !line[i + 7] && !line[i + 8] && !line[i + 9] && !line[i + 10];
                            if (before || after) p += 40;
                        }
                    }
                }
            }
            for (int r = 0; r < size - 1; r++)
                for (int c = 0; c < size - 1; c++)
                    if (m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c] && m[r, c] == m[r + 1, c + 1]) p += 3;
            int dark = 0;
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (m[r, c]) dark++;
            int k2 = Math.Abs(dark * 20 - size * size * 10) / (size * size);
            p += k2 * 10;
            return p;
        }
    }
}
