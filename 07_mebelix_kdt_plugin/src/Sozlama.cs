// MebeliX qo'shimcha — sozlamalar. Fayl: plagin DLL yonidagi `mebelix_kdt.ini` (kalit=qiymat, UTF-8).
// Fayl bo'lmasa standart qiymatlar bilan yaratiladi. KDT ning o'z sozlamalariga (Config\*.db) TEGILMAYDI.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Mebelix.KdtQoshimcha
{
    public class Sozlama
    {
        public string Fayl;

        // --- umumiy
        public bool Yoqilgan = true;                 // butun qo'shimcha (0 = plagin hech narsa qilmaydi)
        public string Parol = "70580124";            // "MebeliX qo'shimcha" sozlamalar oynasi paroli

        // --- prijim bosimi (rele -> klapan -> 2 regulyator)
        public bool BosimYoqilgan = true;
        public string BosimRejim = "avto";           // ochiq | avto | 1 | 2   (1 = rele o'chiq, 2 = rele yoniq — qo'lda)
        // avto qoidalar jadvali (tartib bilan, birinchi mos kelgani ishlaydi; hech biri mos kelmasa — Давление 1)
        public List<Qoida> Qoidalar = Qoida.Standart();
        public string ReleCom = "";                  // bo'sh = CH340 avtomatik (KDT PLC porti hech qachon olinmaydi)
        public bool Bosim2ReleYoniq = true;          // rele YONIQ = Давление 2 (past)
        public string Bosim1Nomi = "Обычное";
        public string Bosim2Nomi = "Щадящее";

        // --- xarita ranglari (MebeliX qatlami)
        public bool RangYoqilgan = true;
        public bool BosimKarta = true;               // bosim kartasi KDT «Авто» tugmalari ostidagi bo'sh joyda (egasi 17.12)
        public bool KorsatkichYoqilgan = true;       // arraga tiqiladigan tomon — miltillovchi ko'rsatkich
        // Xaritada tekstura chiziqlari (egasi 17.12: tekstura listniki — teksturali listdan kesilgan HAR detal teksturali, yo'nalishi
        // listdagidek; stanokka tiqishda tomonlarni aniqlash): avto — teksturali listlarda (biror detali fayl/MES bo'yicha teksturali
        // yoki shu material teksturali); hammasi — har listda; ochiq — plagin chizmaydi
        public string TeksturaChiziq = "avto";
        // Butun (odatiy) list o'lchamlari — «ombordan» (jigarrang) belgisi bunday listga qo'yilgan bo'lsa ham list KDT rangida qoladi
        // (egasi 18.12: ombordan — omborga qo'yilgan qoldiq bo'lak, butun list o'lchamida bo'lmaydi). Shu ishdagi belgisiz listlar
        // o'lchamlari ham avtomatik butun list hisoblanadi.
        public string StandartListlar = "2750x1830;2800x2070;2440x1220";

        // --- arralar (asosiy va podrezka): kesish masofasi chegarasi va ogohlantirish
        public bool ArraYoqilgan = true;
        public double LimitAsosiy = 10000;           // m; 0 = ogohlantirish yo'q
        public double LimitPodrezka = 4000;          // m (kichik arra 2-3 barobar kam chidaydi)
        public int OgohOraliq = 10;                  // ogohlantirish yopilgandan keyin qayta chiqish oralig'i
        public string OgohBirlik = "daqiqa";         // soniya | daqiqa
        public string PodrezkaManba = "doim";         // egasi 17.12: kesishda podrezka doim yoniq (avto — ButtonX aniqlangach)
        public int StatOraliq = 60;                  // soniya: hisoblagichni saqlash va MES ga statistika yuborish oralig'i        // avto (KDT tugmasi holati) | doim | hech

        // --- MES
        public bool MesYoqilgan = false;             // stanokda sinalgach yoqiladi
        public string MesUrl = "https://mes.mebelix.uz";
        public string MesToken = "";                 // bo'sh = %APPDATA%\MebelixAgent\.env dagi BRIDGE_TOKEN
        public bool MesChek = true;                  // skan bilan birga MES cheki chiqsin (print_label)
        // Har kesilgan detalga stanokda chek (egasi 2026-12-17): MES siz yoki begona fayl — chekni plagin chiqaradi (Chek.cs).
        // Sukut 0: KDT ning o'z yorliq chiqarishi yoqilgan bo'lsa ikki chek chiqmasin — stanokda tekshirib yoqiladi.
        public bool ChekLokal = false;
        public string ChekPrinter = "";              // bo'sh = tanish yorliq printeri avtomatik; png:<papka> = sinov (PNG fayl)
        public string StanokNomi = "KDT";            // chek sarlavhasida

        public static Sozlama Yukla(string papka)
        {
            var s = new Sozlama { Fayl = Path.Combine(papka, "mebelix_kdt.ini") };
            try
            {
                if (!File.Exists(s.Fayl)) { s.Saqla(); return s; }
                bool qoidaBor = false;
                foreach (var q in File.ReadAllLines(s.Fayl, Encoding.UTF8))
                {
                    string t = q.Trim();
                    if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
                    int i = t.IndexOf('='); if (i < 0) continue;
                    string k = t.Substring(0, i).Trim(), v = t.Substring(i + 1).Trim();
                    double d;
                    switch (k)
                    {
                        case "Yoqilgan": s.Yoqilgan = v != "0"; break;
                        case "Parol": s.Parol = v; break;
                        case "BosimYoqilgan": s.BosimYoqilgan = v != "0"; break;
                        case "BosimRejim": s.BosimRejim = v; break;
                        case "Qoida": { var q2 = Qoida.Oqi(v); if (q2 != null) { if (!qoidaBor) { s.Qoidalar.Clear(); qoidaBor = true; } s.Qoidalar.Add(q2); } } break;
                        case "ReleCom": s.ReleCom = v; break;
                        case "Bosim2ReleYoniq": s.Bosim2ReleYoniq = v != "0"; break;
                        case "Bosim1Nomi": s.Bosim1Nomi = v; break;
                        case "Bosim2Nomi": s.Bosim2Nomi = v; break;
                        case "RangYoqilgan": s.RangYoqilgan = v != "0"; break;
                        case "KorsatkichYoqilgan": s.KorsatkichYoqilgan = v != "0"; break;
                        case "BosimKarta": s.BosimKarta = v != "0"; break;
                        case "MesYoqilgan": s.MesYoqilgan = v == "1"; break;
                        case "ArraYoqilgan": s.ArraYoqilgan = v != "0"; break;
                        case "LimitAsosiy": if (Son(v, out d)) s.LimitAsosiy = d; break;
                        case "LimitPodrezka": if (Son(v, out d)) s.LimitPodrezka = d; break;
                        case "OgohOraliq": if (Son(v, out d)) s.OgohOraliq = (int)d; break;
                        case "OgohBirlik": s.OgohBirlik = v; break;
                        case "PodrezkaManba": s.PodrezkaManba = v; break;
                        case "TeksturaChiziq": s.TeksturaChiziq = v == "teksturali" ? "avto" : v; break;
                        case "StandartListlar": s.StandartListlar = v; break;
                        case "StatOraliq": if (Son(v, out d) && d >= 5) s.StatOraliq = (int)d; break;
                        case "MesUrl": s.MesUrl = v; break;
                        case "MesToken": s.MesToken = v; break;
                        case "MesChek": s.MesChek = v != "0"; break;
                        case "ChekLokal": s.ChekLokal = v == "1"; break;
                        case "ChekPrinter": s.ChekPrinter = v; break;
                        case "StanokNomi": if (v.Length > 0) s.StanokNomi = v; break;
                    }
                }
            }
            catch (Exception x) { Jurnal.Yoz("Sozlama o'qilmadi: " + x.Message); }
            return s;
        }

        static bool Son(string v, out double d)
        {
            return double.TryParse(v.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out d);
        }

        public void Saqla()
        {
            var ic = CultureInfo.InvariantCulture;
            var b = new StringBuilder();
            b.AppendLine("# MebeliX qo'shimcha — KDT uchun (MebeliX mulki). KDT dasturi va uning sozlamalari o'zgartirilmaydi.");
            b.AppendLine("Yoqilgan=" + (Yoqilgan ? "1" : "0"));
            b.AppendLine("Parol=" + Parol);
            b.AppendLine("# Prijim bosimi: rele -> klapan -> Давление 1 (oddiy) / Давление 2 (past)");
            b.AppendLine("BosimYoqilgan=" + (BosimYoqilgan ? "1" : "0"));
            b.AppendLine("# ochiq | avto | 1 (qo'lda, rele o'chiq) | 2 (qo'lda, rele yoniq)");
            b.AppendLine("BosimRejim=" + BosimRejim);
            b.AppendLine("# Avto qoidalar: Qoida=yoqilgan|nomi|material so'zlari (;)|qalinlik <= mm|balka ostidagi eni < mm|natija (1/2)");
            b.AppendLine("#   bo'sh yoki 0 = shart tekshirilmaydi; qatorning BARCHA berilgan shartlari bajarilsa — natija. Tartib bilan.");
            foreach (var q in Qoidalar) b.AppendLine("Qoida=" + q.Yoz());
            b.AppendLine("ReleCom=" + ReleCom);
            b.AppendLine("Bosim2ReleYoniq=" + (Bosim2ReleYoniq ? "1" : "0"));
            b.AppendLine("Bosim1Nomi=" + Bosim1Nomi);
            b.AppendLine("Bosim2Nomi=" + Bosim2Nomi);
            b.AppendLine("# Kesish xaritasida MebeliX ranglari va arraga tiqish tomoni ko'rsatkichi");
            b.AppendLine("RangYoqilgan=" + (RangYoqilgan ? "1" : "0"));
            b.AppendLine("KorsatkichYoqilgan=" + (KorsatkichYoqilgan ? "1" : "0"));
            b.AppendLine("BosimKarta=" + (BosimKarta ? "1" : "0"));
            b.AppendLine("# Arralar: kesish masofasi chegarasi (m, 0 = o'chiq) va ogohlantirish qayta chiqish oralig'i (soniya|daqiqa)");
            b.AppendLine("ArraYoqilgan=" + (ArraYoqilgan ? "1" : "0"));
            b.AppendLine("LimitAsosiy=" + LimitAsosiy.ToString(ic));
            b.AppendLine("LimitPodrezka=" + LimitPodrezka.ToString(ic));
            b.AppendLine("OgohOraliq=" + OgohOraliq);
            b.AppendLine("OgohBirlik=" + OgohBirlik);
            b.AppendLine("# Podrezka metraji: avto (KDT dagi «Подрезная пила» tugmasi yoniq bo'lsa) | doim | hech");
            b.AppendLine("PodrezkaManba=" + PodrezkaManba);
            b.AppendLine("TeksturaChiziq=" + TeksturaChiziq);
            b.AppendLine("# Butun list o'lchamlari (UxE; ; bilan) — «ombordan» rangi bunday listga chizilmaydi");
            b.AppendLine("StandartListlar=" + StandartListlar);
            b.AppendLine("StatOraliq=" + StatOraliq);
            b.AppendLine("# MES: kesilgan detal skani + MES cheki");
            b.AppendLine("MesYoqilgan=" + (MesYoqilgan ? "1" : "0"));
            b.AppendLine("MesUrl=" + MesUrl);
            b.AppendLine("MesToken=" + MesToken);
            b.AppendLine("MesChek=" + (MesChek ? "1" : "0"));
            b.AppendLine("# Har kesilgan detalga stanokda MES cheki (MES siz / begona fayl; MES o'chiq bo'lsa ham). Yoqilsa KDT ning o'z chop etishi");
            b.AppendLine("# (Параметры → Этикетка → Печать) operator tomonidan «Не печатать» qilinadi — ikki chek chiqmasin. ChekPrinter bo'sh = avtomatik");
            b.AppendLine("ChekLokal=" + (ChekLokal ? "1" : "0"));
            b.AppendLine("ChekPrinter=" + ChekPrinter);
            b.AppendLine("StanokNomi=" + StanokNomi);
            try { File.WriteAllText(Fayl, b.ToString(), new UTF8Encoding(true)); }
            catch (Exception x) { Jurnal.Yoz("Sozlama saqlanmadi: " + x.Message); }
        }
    }

    /// <summary>Bosim avto qoidasi (sozlamalar jadvalidagi bitta qator).</summary>
    public class Qoida
    {
        public bool Yoqilgan = true;
        public string Nomi = "", Material = "";
        public double QalinlikMax, EniMax;     // 0 = tekshirilmaydi
        public int Natija = 2;

        public static List<Qoida> Standart()
        {
            return new List<Qoida>
            {
                new Qoida { Nomi = "HDF / fanera", Material = "HDF;XDF;ХДФ;ДВП;DVP;fanera;фанера;faner" },
                new Qoida { Nomi = "Yupqa material", QalinlikMax = 6 },
                new Qoida { Nomi = "Tor detal balka ostida", EniMax = 200 },
            };
        }

        public bool Mos(string material, double qalinlik, double eni, out string sabab)
        {
            sabab = "";
            if (!Yoqilgan) return false;
            bool shart = false; var ic = CultureInfo.InvariantCulture; var t = new List<string>();
            if (Material.Trim().Length > 0)
            {
                shart = true;
                string m = (material ?? "").ToLowerInvariant(), topildi = null;
                foreach (var k in Material.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
                    if (k.Trim().Length > 0 && m.Contains(k.Trim().ToLowerInvariant())) { topildi = k.Trim(); break; }
                if (topildi == null) return false;
                t.Add("material «" + topildi + "»");
            }
            if (QalinlikMax > 0) { shart = true; if (!(qalinlik > 0 && qalinlik <= QalinlikMax)) return false; t.Add("qalinlik " + qalinlik.ToString("0.#", ic) + " ≤ " + QalinlikMax.ToString(ic)); }
            if (EniMax > 0) { shart = true; if (!(eni > 0 && eni < EniMax)) return false; t.Add("balka ostidagi eni " + eni.ToString("0", ic) + " < " + EniMax.ToString(ic)); }
            if (!shart) return false;
            sabab = Nomi + ": " + string.Join(", ", t);
            return true;
        }

        public string Yoz()
        {
            var ic = CultureInfo.InvariantCulture;
            return (Yoqilgan ? "1" : "0") + "|" + Nomi.Replace("|", "/") + "|" + Material.Replace("|", "/") + "|" + QalinlikMax.ToString(ic) + "|" + EniMax.ToString(ic) + "|" + Natija;
        }

        public static Qoida Oqi(string v)
        {
            var p = v.Split('|');
            if (p.Length < 6) return null;
            var q = new Qoida { Yoqilgan = p[0].Trim() != "0", Nomi = p[1].Trim(), Material = p[2].Trim() };
            double d; int n;
            if (double.TryParse(p[3].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out d)) q.QalinlikMax = d;
            if (double.TryParse(p[4].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out d)) q.EniMax = d;
            if (int.TryParse(p[5].Trim(), out n) && (n == 1 || n == 2)) q.Natija = n;
            return q;
        }
    }

    /// <summary>Plagin jurnali: KDT papkasi\Log\MebeliX\yyyy-MM-dd.log. Hech qachon istisno chiqarmaydi.</summary>
    public static class Jurnal
    {
        static readonly object qulf = new object();
        public static string Papka;
        public static void Yoz(string s)
        {
            try
            {
                lock (qulf)
                {
                    if (Papka == null) return;
                    Directory.CreateDirectory(Papka);
                    File.AppendAllText(Path.Combine(Papka, DateTime.Now.ToString("yyyy-MM-dd") + ".log"),
                        DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n", new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }
}
