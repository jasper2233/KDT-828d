// MebeliX qo'shimcha — prijim (havo) bosimi: rele -> klapan -> 2 ta qo'lda sozlangan regulyator.
// Avto qoida: material (HDF, fanera…), qalinlik va balka ostidagi bo'lak eni bo'yicha. Rele YONIQ = Давление 2 (past).
// Ma'lumot KDT plagin hodisalaridan: OnLargeBoardStarted -> list materiali/qalinligi,
// OnProcessStarted -> kesilayotgan polosa(lar) o'lchami.
using System;
using System.Globalization;
using System.Linq;

namespace Mebelix.KdtQoshimcha
{
    public class Bosim : IDisposable
    {
        readonly Sozlama soz;
        readonly Rele rele = new Rele();
        public int Joriy;                 // 0 = noma'lum, 1, 2
        public string Sabab = "";
        public string Material = "";
        public double Qalinlik, Eni;
        public int Almashuv;
        readonly string plcPort;

        public Bosim(Sozlama s, string kdtPlcPort)
        {
            soz = s; plcPort = kdtPlcPort;
            if (soz.BosimYoqilgan) Ulan();
        }

        public bool Ulangan { get { return rele.Ulangan; } }
        public string Port { get { return rele.Port; } }
        public string Xato { get { return rele.Xato; } }

        public void Ulan()
        {
            if (!rele.Ulan(soz.ReleCom, plcPort)) Jurnal.Yoz("Rele: " + rele.Xato);
            else Jurnal.Yoz("Rele ulandi: " + rele.Port);
            Joriy = 0;
        }

        public void List(string material, double qalinlik) { Material = material ?? ""; Qalinlik = qalinlik; Qaror(); }
        double? ekranQulf;          // oldindan almashtirilgandan keyin ekrandagi ESKI qiymat (u o'zgarmaguncha e'tiborsiz)
        public double OxirgiEkran;
        public Action<double> EkranOzgardi;   // o'rganish uchun (Plagin)

        /// <summary>Balka ostidagi o'lcham: KDT ekranidagi "Ширина обработки" (tbxCutWidth) — har polosada o'zgaradi.</summary>
        public void Polosa(double eni)
        {
            if (Math.Abs(eni - OxirgiEkran) < 0.01) return;
            OxirgiEkran = eni;
            var h = EkranOzgardi; if (h != null) try { h(eni); } catch { }
            if (ekranQulf.HasValue && Math.Abs(eni - ekranQulf.Value) < 0.01) return;
            ekranQulf = null;
            if (Math.Abs(eni - Eni) < 0.01) return;
            Eni = eni; Qaror();
        }

        /// <summary>Ekran maydoni topilmagan holat uchun: polosa o'lchamidan (o'rganishga ta'sir qilmaydi).</summary>
        public void PolosaTaxmin(double eni) { if (eni <= 0 || Math.Abs(eni - Eni) < 0.01) return; Eni = eni; Qaror(); }

        /// <summary>Oldingi polosa tugadi — keyingi polosaning balka ostidagi eni oldindan ma'lum: bosim balka
        /// tushishidan OLDIN almashtiriladi. Ekran yangilanmaguncha uning eski qiymati qarorni qaytarmaydi.</summary>
        public void Oldindan(double eni)
        {
            if (eni <= 0) return;
            ekranQulf = OxirgiEkran;
            Jurnal.Yoz("Keyingi polosa eni (oldindan): " + eni.ToString("0.#", CultureInfo.InvariantCulture));
            if (Math.Abs(eni - Eni) < 0.01) return;
            Eni = eni; Qaror();
        }

        static bool Kalit(string matn, string royxat)
        {
            if (string.IsNullOrEmpty(matn) || string.IsNullOrEmpty(royxat)) return false;
            string m = matn.ToLowerInvariant();
            return royxat.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Any(k => k.Trim().Length > 0 && m.Contains(k.Trim().ToLowerInvariant()));
        }

        readonly object qulf = new object();

        public void Qaror() { lock (qulf) QarorIchki(); }

        void QarorIchki()
        {
            if (!soz.Yoqilgan || !soz.BosimYoqilgan || soz.BosimRejim == "ochiq")
            {
                // funksiya o'chiq — rele o'chiq holatda qoldiriladi (Давление 1, regulyator qo'lda)
                if (Joriy != 0 && rele.Ulangan) { rele.Ochir(); Jurnal.Yoz("Bosim funksiyasi o'chirildi — rele o'chiq"); }
                Joriy = 0; Sabab = "funksiya o'chiq"; return;
            }
            int kerak; string sabab;
            var ic = CultureInfo.InvariantCulture;
            if (soz.BosimRejim == "1") { kerak = 1; sabab = "qo'lda"; }
            else if (soz.BosimRejim == "2") { kerak = 2; sabab = "qo'lda"; }
            else
            {
                kerak = 1; sabab = "hech bir qoida mos emas (material " + Material + ", " + Qalinlik.ToString("0.#", ic) + " mm, eni " + Eni.ToString("0", ic) + ")";
                foreach (var q in soz.Qoidalar)
                {
                    string sb;
                    if (q.Mos(Material, Qalinlik, Eni, out sb)) { kerak = q.Natija; sabab = sb; break; }
                }
            }
            Sabab = sabab;
            if (kerak == Joriy || !rele.Ulangan) return;
            bool yoq = (kerak == 2) == soz.Bosim2ReleYoniq;
            if (yoq) rele.Yoq(); else rele.Ochir();
            if (Joriy != 0) Almashuv++;
            Joriy = kerak;
            Jurnal.Yoz("Bosim -> " + kerak + " (" + (kerak == 1 ? soz.Bosim1Nomi : soz.Bosim2Nomi) + "): " + sabab);
        }

        public void Dispose() { rele.Dispose(); }
    }
}
