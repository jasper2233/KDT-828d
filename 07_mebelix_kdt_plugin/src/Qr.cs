// MebeliX qo'shimcha — QR kod (ISO/IEC 18004): bayt rejimi, xato tuzatish M (15%), 1–10 versiyalar (M da 213 baytgacha).
// Tashqi kutubxonasiz (.NET 4.7.2, C# 5). Chek QR'i shu yerda yasaladi: MES nusxasi QR'i yoki `MXKDT:<yozuv id>`.
// Tekshiruv: stendda chizilgan cheklar OpenCV dekoderi bilan o'qiladi (_sinov\v7_sinov, `chek` rejimi).
using System;
using System.Collections.Generic;
using System.Text;

namespace Mebelix.KdtQoshimcha
{
    public sealed class Qr
    {
        public readonly int Versiya, Olcham;
        public int TanlanganNiqob { get; private set; }   // 0..7 — sinov uchun
        readonly bool[,] modul;     // [qator, ustun], true = qora
        readonly bool[,] funksiya;

        public bool Qora(int qator, int ustun) { return modul[qator, ustun]; }

        // M darajasi, versiya 1..10: blokdagi EC baytlar soni, bloklar soni, jami (xom) baytlar
        static readonly int[] EcBlokda = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
        static readonly int[] Bloklar = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };
        static readonly int[] JamiBayt = { 0, 26, 44, 70, 100, 134, 172, 196, 242, 292, 346 };
        static readonly int[][] Tekislash =
        {
            new int[0], new int[0], new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 },
            new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 },
        };

        public static Qr Yasa(string matn)
        {
            var b = Encoding.UTF8.GetBytes(matn ?? "");
            for (int v = 1; v <= 10; v++)
            {
                int sigim = (JamiBayt[v] - Bloklar[v] * EcBlokda[v]) * 8;
                int kerak = 4 + (v < 10 ? 8 : 16) + b.Length * 8;
                if (kerak <= sigim) return new Qr(v, b);
            }
            throw new ArgumentException("QR uchun matn juda uzun (" + b.Length + " bayt, ko'pi bilan 213)");
        }

        Qr(int v, byte[] malumot)
        {
            Versiya = v; Olcham = v * 4 + 17;
            modul = new bool[Olcham, Olcham]; funksiya = new bool[Olcham, Olcham];
            FunksiyaChiz();
            var kodlar = EcVaAralash(Kodla(malumot));
            KodlarniJoyla(kodlar);
            // eng kam jarimali niqob
            int eng = 0; long engJarima = long.MaxValue;
            for (int m = 0; m < 8; m++)
            {
                Niqob(m); FormatChiz(m);
                long j = Jarima();
                if (j < engJarima) { engJarima = j; eng = m; }
                Niqob(m);   // XOR — qaytadi
            }
            Niqob(eng); FormatChiz(eng);
            TanlanganNiqob = eng;
        }

        // ------------------------------------------------------------------ ma'lumot bitlari
        byte[] Kodla(byte[] b)
        {
            int sigim = (JamiBayt[Versiya] - Bloklar[Versiya] * EcBlokda[Versiya]) * 8;
            var bit = new List<bool>();
            Action<int, int> qosh = (qiymat, n) => { for (int i = n - 1; i >= 0; i--) bit.Add(((qiymat >> i) & 1) != 0); };
            qosh(4, 4);                                   // bayt rejimi 0100
            qosh(b.Length, Versiya < 10 ? 8 : 16);
            foreach (var x in b) qosh(x, 8);
            qosh(0, Math.Min(4, sigim - bit.Count));     // terminator
            while (bit.Count % 8 != 0) bit.Add(false);
            for (int pad = 0xEC; bit.Count < sigim; pad ^= 0xEC ^ 0x11) qosh(pad, 8);
            var r = new byte[bit.Count / 8];
            for (int i = 0; i < bit.Count; i++) if (bit[i]) r[i >> 3] |= (byte)(1 << (7 - (i & 7)));
            return r;
        }

        byte[] EcVaAralash(byte[] data)
        {
            int nb = Bloklar[Versiya], ec = EcBlokda[Versiya], jami = JamiBayt[Versiya];
            int qisqaSoni = nb - jami % nb, qisqaUzun = jami / nb;
            var bo = Bolinuvchi(ec);
            var bloklar = new List<byte[]>();
            int k = 0;
            for (int i = 0; i < nb; i++)
            {
                int dl = qisqaUzun - ec + (i < qisqaSoni ? 0 : 1);
                var d = new byte[dl]; Array.Copy(data, k, d, 0, dl); k += dl;
                var e = Qoldiq(d, bo);
                var blok = new byte[qisqaUzun + 1];
                Array.Copy(d, 0, blok, 0, dl);
                Array.Copy(e, 0, blok, blok.Length - ec, ec);
                bloklar.Add(blok);
            }
            var r = new List<byte>(jami);
            for (int i = 0; i < qisqaUzun + 1; i++)
                for (int j = 0; j < nb; j++)
                    if (i != qisqaUzun - ec || j >= qisqaSoni) r.Add(bloklar[j][i]);   // qisqa bloklarning bo'sh joyi tashlanadi
            return r.ToArray();
        }

        static int Kopayt(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= ((y >> i) & 1) * x; }
            return z;
        }

        static byte[] Bolinuvchi(int daraja)
        {
            var r = new byte[daraja]; r[daraja - 1] = 1;
            int ildiz = 1;
            for (int i = 0; i < daraja; i++)
            {
                for (int j = 0; j < daraja; j++) { r[j] = (byte)Kopayt(r[j], ildiz); if (j + 1 < daraja) r[j] ^= r[j + 1]; }
                ildiz = Kopayt(ildiz, 0x02);
            }
            return r;
        }

        static byte[] Qoldiq(byte[] data, byte[] bo)
        {
            var r = new byte[bo.Length];
            foreach (var b in data)
            {
                int f = b ^ r[0];
                Array.Copy(r, 1, r, 0, r.Length - 1); r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++) r[i] ^= (byte)Kopayt(bo[i], f);
            }
            return r;
        }

        // ------------------------------------------------------------------ chizish (x = ustun, y = qator)
        void Qoy(int x, int y, bool qora) { modul[y, x] = qora; funksiya[y, x] = true; }

        void FunksiyaChiz()
        {
            for (int i = 0; i < Olcham; i++) { Qoy(6, i, i % 2 == 0); Qoy(i, 6, i % 2 == 0); }
            Topuvchi(3, 3); Topuvchi(Olcham - 4, 3); Topuvchi(3, Olcham - 4);
            var t = Tekislash[Versiya]; int n = t.Length;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (!(i == 0 && j == 0 || i == 0 && j == n - 1 || i == n - 1 && j == 0)) Tekis(t[i], t[j]);
            FormatChiz(0);
            VersiyaChiz();
        }

        void Topuvchi(int x, int y)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int d = Math.Max(Math.Abs(dx), Math.Abs(dy)), xx = x + dx, yy = y + dy;
                    if (xx >= 0 && xx < Olcham && yy >= 0 && yy < Olcham) Qoy(xx, yy, d != 2 && d != 4);
                }
        }

        void Tekis(int x, int y)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++) Qoy(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        static bool Bit(int x, int i) { return ((x >> i) & 1) != 0; }

        void FormatChiz(int niqob)
        {
            int data = (0 << 3) | niqob;                 // M darajasi = 00
            int q = data;
            for (int i = 0; i < 10; i++) q = (q << 1) ^ ((q >> 9) * 0x537);
            int b = ((data << 10) | q) ^ 0x5412;
            for (int i = 0; i <= 5; i++) Qoy(8, i, Bit(b, i));
            Qoy(8, 7, Bit(b, 6)); Qoy(8, 8, Bit(b, 7)); Qoy(7, 8, Bit(b, 8));
            for (int i = 9; i < 15; i++) Qoy(14 - i, 8, Bit(b, i));
            for (int i = 0; i < 8; i++) Qoy(Olcham - 1 - i, 8, Bit(b, i));
            for (int i = 8; i < 15; i++) Qoy(8, Olcham - 15 + i, Bit(b, i));
            Qoy(8, Olcham - 8, true);                    // doim qora modul
        }

        void VersiyaChiz()
        {
            if (Versiya < 7) return;
            int q = Versiya;
            for (int i = 0; i < 12; i++) q = (q << 1) ^ ((q >> 11) * 0x1F25);
            int b = (Versiya << 12) | q;
            for (int i = 0; i < 18; i++)
            {
                bool bit = Bit(b, i); int a = Olcham - 11 + i % 3, c = i / 3;
                Qoy(a, c, bit); Qoy(c, a, bit);
            }
        }

        void KodlarniJoyla(byte[] kod)
        {
            int i = 0, jami = kod.Length * 8;
            for (int ong = Olcham - 1; ong >= 1; ong -= 2)
            {
                if (ong == 6) ong = 5;
                for (int v = 0; v < Olcham; v++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = ong - j;
                        bool yuqoriga = ((ong + 1) & 2) == 0;
                        int y = yuqoriga ? Olcham - 1 - v : v;
                        if (!funksiya[y, x] && i < jami) { modul[y, x] = Bit(kod[i >> 3], 7 - (i & 7)); i++; }
                    }
            }
        }

        void Niqob(int m)
        {
            for (int y = 0; y < Olcham; y++)
                for (int x = 0; x < Olcham; x++)
                {
                    if (funksiya[y, x]) continue;
                    bool inv;
                    switch (m)
                    {
                        case 0: inv = (x + y) % 2 == 0; break;
                        case 1: inv = y % 2 == 0; break;
                        case 2: inv = x % 3 == 0; break;
                        case 3: inv = (x + y) % 3 == 0; break;
                        case 4: inv = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: inv = x * y % 2 + x * y % 3 == 0; break;
                        case 6: inv = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: inv = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (inv) modul[y, x] = !modul[y, x];
                }
        }

        // ------------------------------------------------------------------ niqob jarimasi (N1..N4)
        long Jarima()
        {
            long r = 0; int n = Olcham;
            for (int yon = 0; yon < 2; yon++)
                for (int a = 0; a < n; a++)
                {
                    int uzun = 0; bool oldingi = false;
                    var qator = new bool[n];
                    for (int b = 0; b < n; b++)
                    {
                        bool c = yon == 0 ? modul[a, b] : modul[b, a];
                        qator[b] = c;
                        if (b > 0 && c == oldingi) uzun++;
                        else { if (uzun >= 5) r += 3 + uzun - 5; uzun = 1; oldingi = c; }
                    }
                    if (uzun >= 5) r += 3 + uzun - 5;
                    // N3: 1011101 va bir tomonida 4 oq (chegara tashqarisi oq)
                    for (int b = -4; b < n; b++)
                    {
                        if (Naqsh(qator, b, new[] { false, false, false, false, true, false, true, true, true, false, true })) r += 40;
                        if (Naqsh(qator, b, new[] { true, false, true, true, true, false, true, false, false, false, false })) r += 40;
                    }
                }
            for (int y = 0; y < n - 1; y++)
                for (int x = 0; x < n - 1; x++)
                {
                    bool c = modul[y, x];
                    if (c == modul[y, x + 1] && c == modul[y + 1, x] && c == modul[y + 1, x + 1]) r += 3;
                }
            long qora = 0;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (modul[y, x]) qora++;
            long jami = (long)n * n;
            long k = (Math.Abs(qora * 20 - jami * 10) + jami - 1) / jami - 1;
            r += k * 10;
            return r;
        }

        static bool Naqsh(bool[] qator, int bosh, bool[] naqsh)
        {
            for (int i = 0; i < naqsh.Length; i++)
            {
                int j = bosh + i;
                bool c = j >= 0 && j < qator.Length && qator[j];
                if (c != naqsh[i]) return false;
            }
            return true;
        }
    }
}
