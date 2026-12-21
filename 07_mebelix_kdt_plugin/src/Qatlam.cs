// MebeliX qo'shimcha — KDT kesish xaritasi ustidagi MebeliX qatlami (KDT jarayoni ichida, KDT fayllari o'zgarmaydi).
//
// Qanday ishlaydi (KDT kutubxonalari tahlili: OZ_PANEL\06_kdt_tahlil\CHIZISH_TAHLIL.md):
//  * KDT xaritani WinForms Panel.Paint ichida `PanelSaw.PanelCut.OpBoardDraw.DrawPanelImage` bilan chizadi
//    (rasm obyekti — `IOpBoardImage` vorislari: OpBoardImage, MulOpBoardImage …). Biz panel Paint ro'yxatidan
//    o'sha obyektni topamiz.
//  * Holat ranglari KDT ning o'z `PanelColorSetting` obyektida: faqat xotirada o'zgartiramiz
//    (kesilyapti = sariq, kesilgan = yashil; kesilmagan ko'k va qoldiq ranglari KDT niki qoladi). Fayl yozilmaydi.
//  * Har detal chizilayotganda KDT `OpBoardDraw.GetTargetBoardShowCode` hodisasini chiqaradi — o'sha paytda
//    Graphics aynan shu listning masshtabi va siljishida turadi. Biz shu yerda detal ustiga MebeliX rangini
//    chizamiz (egasi 17.12): nostandart — binafsha (yarim shaffof); omborga qoladigan qoldiq — firuza, TO'LIQ,
//    markazida katta qora «OMBORGA», kesilgandan KEYIN HAM (egasi 18.12); ombordan olingan list — och jigarrang, TO'LIQ, list markazida katta qora
//    «OMBORDAN». Mijozga ketadigan qoldiq — KDT rangida (MebeliX chizmaydi). KDT o'lcham raqamlari bo'yoqdan
//    KEYIN KDT ning o'z DrawRectSize i bilan qayta yoziladi (yopilmaydi). Kesilayotgan (KDT sariq —
//    GetCurrentCutIdHashtableMultiple) va kesilgan (yashil) detalga MebeliX rangi chizilmaydi.
//  * Panel Paint ro'yxatiga KDT dan KEYIN qo'shilgan ishlovchi: tekstura chiziqlari; kesilayotgan polosaning
//    arraga tiqiladigan tomoni — miltillovchi sariq-qora o'q (KDT ning qizil uchburchagi yonida, uni yopmaydi).
// Hech bir istisno KDT ga chiqmaydi.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using PanelSaw.Base;

namespace Mebelix.KdtQoshimcha
{
    public class Qatlam
    {
        const BindingFlags HAMMA = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // MebeliX ranglari (tsex bilan kelishilgan, 2026-12-16)
        public static readonly Color NOSTANDART = Color.FromArgb(150, 0xA7, 0x8B, 0xFA);
        public static readonly Color OMBOR = Color.FromArgb(235, 0x0F, 0xA3, 0xA3);         // omborga qoladigan qoldiq — firuza, to'liq (egasi 17.12)
        public static readonly Color QOLDIQ_LIST = Color.FromArgb(235, 0xC8, 0x9B, 0x6E);   // ombordan olingan list — och jigarrang, to'liq (egasi 17.12)
        public static readonly Color KESILYAPTI = Color.FromArgb(170, 255, 214, 0);    // sariq
        public static readonly Color KESILGAN = Color.FromArgb(150, 0x22, 0xC5, 0x5E);  // yashil
        public static readonly Color TEKSTURA = Color.FromArgb(235, 85, 85, 85);       // to'q kulrang (KDT kumushi ochiq fonda xira)
        const float TEKSTURA_PX = 1.0f;                                                 // tekstura chizig'i qalinligi, ekran px (ingichka — egasi)
        const float TOLQIN_A_PX = 1.5f, TOLQIN_L_PX = 16f;                              // to'lqin: amplituda va to'lqin uzunligi, ekran px

        readonly Sozlama soz;
        readonly Plagin plagin;
        readonly List<Ulanish> ulanishlar = new List<Ulanish>();
        readonly List<object> keshlar = new List<object>();      // chap arra paneli chizuvchilari (CutBoardDraw*): rang keshi
        readonly HashSet<string> yozilgan = new HashSet<string>(); // ulanmagan xarita turlari — jurnalga bir marta
        readonly Timer miltillash = new Timer { Interval = 450 };
        public bool Yonib;          // miltillash fazasi
        public string JoriyListMatni = "";   // bosim kartasi uchun: «Текстура: есть/нет · material · qalinlik» (xaritadagi joriy list)

        public Qatlam(Sozlama s, Plagin p)
        {
            soz = s; plagin = p;
            miltillash.Tick += (o, e) =>
            {
                try { Yonib = !Yonib; foreach (var u in ulanishlar) u.OqniYangila(); } catch { }
            };
            miltillash.Start();
        }

        public int UlanishSoni { get { return ulanishlar.Count; } }

        /// <summary>Forma boshqaruvlarini aylanib, KDT xarita panellarini topadi va ulaydi (UI oqimida chaqiriladi).</summary>
        public void Izla(Control ildiz)
        {
            try
            {
                var evtKey = typeof(Control).GetField("EventPaint", BindingFlags.Static | BindingFlags.NonPublic);
                var evtProp = typeof(System.ComponentModel.Component).GetProperty("Events", HAMMA);
                if (evtKey == null || evtProp == null) return;
                object kalit = evtKey.GetValue(null);
                var stek = new Stack<Control>(); stek.Push(ildiz);
                while (stek.Count > 0)
                {
                    var c = stek.Pop();
                    foreach (Control b in c.Controls) stek.Push(b);
                    if (ulanishlar.Exists(x => x.Panel == c)) continue;
                    var list = (System.ComponentModel.EventHandlerList)evtProp.GetValue(c, null);
                    var d = list == null ? null : list[kalit];
                    if (d == null) continue;
                    foreach (var h in d.GetInvocationList())
                    {
                        if (h.Target == null || !Vorismi(h.Target.GetType(), "PanelSaw.PanelCut.IOpBoardImage")) continue;
                        string sabab;
                        var u = Ulanish.Yarat(this, (Panel)c, h.Target, out sabab);
                        if (u != null) { ulanishlar.Add(u); Jurnal.Yoz("Xarita paneli ulandi: " + h.Target.GetType().FullName + " (" + c.Name + ")"); }
                        else
                        {
                            // arra paneli (CutBoardImage) — chizuvchisi OpBoardDraw emas, bu odatiy; boshqa turlar — ofis uchun bir marta
                            string turNomi = h.Target.GetType().FullName;
                            if (!Vorismi(h.Target.GetType(), "PanelSaw.BoardCut.CutBoardImage") && yozilgan.Add(turNomi))
                                Jurnal.Yoz("Xarita paneli ulanmadi: " + turNomi + " (" + c.Name + "): " + sabab + "\r\n  tarkibi: " + Ulanish.Tarkib(h.Target));
                            KeshniQosh(h.Target);
                        }
                        break;
                    }
                }
            }
            catch (Exception x) { Jurnal.Yoz("Qatlam.Izla: " + x); }
        }

        /// <summary>Chap (arra) paneli: KDT ning o'sha `PanelColorSetting` ini ishlatadi, lekin cho'tkalarni keshlaydi —
        /// rang o'zgargach `DisposeCachedBrushes()` chaqiriladi.</summary>
        void KeshniQosh(object rasm)
        {
            try
            {
                for (var t = rasm.GetType(); t != null; t = t.BaseType)
                    foreach (var f in t.GetFields(HAMMA | BindingFlags.DeclaredOnly))
                    {
                        var o = f.GetValue(rasm);
                        if (o == null || o.GetType().GetMethod("DisposeCachedBrushes", HAMMA) == null || keshlar.Contains(o)) continue;
                        keshlar.Add(o); Jurnal.Yoz("Arra paneli chizuvchisi topildi: " + o.GetType().FullName);
                    }
                KeshniTozala();
            }
            catch { }
        }

        public void KeshniTozala()
        {
            foreach (var o in keshlar) try { o.GetType().GetMethod("DisposeCachedBrushes", HAMMA).Invoke(o, null); } catch { }
        }

        static bool Vorismi(Type t, string nom)
        {
            for (; t != null; t = t.BaseType) if (t.FullName == nom) return true;
            return false;
        }

        /// <summary>KDT keyingi kesadigan polosa (xaritadagi xaki ramka): opb.NextMachiMiddleBoard.MachiningMidBoardList[0].waitBoard.</summary>
        public MiddleBoard KeyingiPolosa()
        {
            foreach (var u in ulanishlar) { var m = u.KeyingiPolosa(); if (m != null) return m; }
            return null;
        }

        public void HammasiniYangila() { foreach (var u in ulanishlar) try { u.Panel.Invalidate(); } catch { } }

        public void RanglarniQoy(bool yoq) { foreach (var u in ulanishlar) u.Ranglar(yoq); KeshniTozala(); }

        // ======================================================================== bitta xarita paneli
        class Ulanish
        {
            Qatlam q;
            public Panel Panel;
            object rasm, chizuvchi;              // IOpBoardImage, OpBoardDraw
            FieldInfo fGraphic, fOpb;
            object rang;                         // PanelColorSetting
            Color asl1, asl2; bool aslBor;
            // shu Paint siklida har list uchun olingan transform (list -> matritsa)
            readonly Dictionary<BoardInfo, Matrix> matritsa = new Dictionary<BoardInfo, Matrix>();
            readonly Dictionary<TargetBoard, BoardInfo> egasi = new Dictionary<TargetBoard, BoardInfo>();
            Rectangle oqJoyi = Rectangle.Empty;
            // shu Paint siklida: list -> KDT kesayotgan detallar id lari (KDT sariq), list -> ombordan olinganmi
            readonly Dictionary<BoardInfo, Hashtable> kesishIdlari = new Dictionary<BoardInfo, Hashtable>();
            readonly Dictionary<BoardInfo, bool> qoldiqListlar = new Dictionary<BoardInfo, bool>();
            MethodInfo olchamM; bool olchamQidirildi;              // KDT OpBoardDraw.DrawRectSize (o'lcham raqamlari)

            // KDT 3.0.2.2 qadoqlangan va chalkashtirilgan: YOPIQ maydon nomlari o'zgargan (stanok 17.12: _callback -> CmYAJSJdhUj,
            // xarita ulanmadi), tur nomlari va OCHIQ a'zolar (GetTargetBoardShowCode, machiningColor, NextMachiMiddleBoard …)
            // saqlangan. Shuning uchun yopiq maydonlar (panelDraw, graphic, opb, PanelColor) avval nom, keyin TUR bo'yicha topiladi.
            public static Ulanish Yarat(Qatlam q, Panel p, object rasm, out string sabab)
            {
                sabab = null;
                var u = new Ulanish { q = q, Panel = p, rasm = rasm };
                var t = rasm.GetType();
                FieldInfo fChiz;
                u.chizuvchi = Qiymat(rasm, "panelDraw", x => Vorismi(x, "PanelSaw.PanelCut.OpBoardDraw"), out fChiz);
                u.fGraphic = TurBoyicha(t, "graphic", x => x == typeof(Graphics));
                u.fOpb = TurBoyicha(t, "opb", OpbMi);
                if (u.chizuvchi == null) { sabab = "OpBoardDraw turidagi maydon (panelDraw) topilmadi yoki bo'sh"; return null; }
                if (u.fGraphic == null) { sabab = "Graphics turidagi maydon (graphic) topilmadi"; return null; }
                // detal chizilayotgan payt — KDT hodisasi (add metodini o'zimiz chaqiramiz)
                var ev = Hodisa(u.chizuvchi.GetType());
                if (ev == null) { sabab = "OpBoardDraw da (TargetBoard, ref string) hodisasi (GetTargetBoardShowCode) topilmadi"; return null; }
                var m = typeof(Ulanish).GetMethod("DetalChizildi", HAMMA);
                var del = Delegate.CreateDelegate(ev.EventHandlerType, u, m);
                ev.GetAddMethod(true).Invoke(u.chizuvchi, new object[] { del });
                p.Paint += u.PanelChizildi;              // KDT nikidan keyin chaqiriladi
                FieldInfo fRang;
                u.rang = Qiymat(u.chizuvchi, "PanelColor", x => x.FullName == "PanelSaw.PanelCut.PanelColorSetting", out fRang);
                u.Ranglar(q.soz.Yoqilgan && q.soz.RangYoqilgan);
                Jurnal.Yoz("Xarita maydonlari: chizuvchi=" + fChiz.Name + ", graphic=" + u.fGraphic.Name + ", opb=" + (u.fOpb != null ? u.fOpb.Name + " : " + u.fOpb.FieldType.Name : "YO'Q") +
                           ", rang=" + (fRang != null ? fRang.Name : "YO'Q") + ", hodisa=" + ev.Name);
                return u;
            }

            static FieldInfo Maydon(Type t, string nom)
            {
                for (; t != null; t = t.BaseType) { var f = t.GetField(nom, HAMMA | BindingFlags.DeclaredOnly); if (f != null) return f; }
                return null;
            }

            /// <summary>Avval nom bo'yicha (turi mos bo'lsa), keyin eng hosila klassdan boshlab turi mos birinchi maydon.</summary>
            static FieldInfo TurBoyicha(Type t, string nom, Func<Type, bool> mos)
            {
                var f = Maydon(t, nom);
                if (f != null && mos(f.FieldType)) return f;
                for (; t != null; t = t.BaseType)
                    foreach (var x in t.GetFields(HAMMA | BindingFlags.DeclaredOnly)) if (mos(x.FieldType)) return x;
                return null;
            }

            /// <summary>Turi mos va qiymati bo'sh bo'lmagan maydon qiymati (nomi bo'yicha afzal).</summary>
            static object Qiymat(object o, string nom, Func<Type, bool> mos, out FieldInfo topildi)
            {
                topildi = null;
                var f = Maydon(o.GetType(), nom);
                if (f != null && mos(f.FieldType)) { var v = f.GetValue(o); if (v != null) { topildi = f; return v; } }
                for (var t = o.GetType(); t != null; t = t.BaseType)
                    foreach (var x in t.GetFields(HAMMA | BindingFlags.DeclaredOnly))
                    {
                        if (!mos(x.FieldType)) continue;
                        var v = x.GetValue(o);
                        if (v != null) { topildi = x; return v; }
                    }
                return null;
            }

            /// <summary>KDT ro'yxat obyekti (opb): OpBoardInfoSelect / SingleOpInfoOne (OpBoardInfoBase vorislari), OpBoardStruct
            /// yoki GetCurrentMachiningBoardList / NextMachiMiddleBoard a'zosi bor tur.</summary>
            static bool OpbMi(Type t)
            {
                if (t.IsPrimitive || t.IsEnum || t == typeof(string) || (t.Namespace ?? "").StartsWith("System")) return false;
                if (Vorismi(t, "PanelSaw.PanelCut.OpBoardInfoBase") || Vorismi(t, "PanelSaw.BoardCut.OpBoardStruct")) return true;
                try { return t.GetMethod("GetCurrentMachiningBoardList", HAMMA, null, Type.EmptyTypes, null) != null || t.GetProperty("NextMachiMiddleBoard", HAMMA) != null; }
                catch { return false; }
            }

            /// <summary>GetTargetBoardShowCode (ochiq) yoki imzosi (TargetBoard, ref string) bo'lgan hodisa.</summary>
            static EventInfo Hodisa(Type t)
            {
                var ev = t.GetEvent("GetTargetBoardShowCode", HAMMA);
                if (ev != null) return ev;
                foreach (var e in t.GetEvents(HAMMA))
                {
                    var inv = e.EventHandlerType.GetMethod("Invoke"); if (inv == null) continue;
                    var ps = inv.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(TargetBoard) && ps[1].ParameterType == typeof(string).MakeByRefType()) return e;
                }
                return null;
            }

            /// <summary>Ulanmagan xarita turi haqida ofis uchun: maydonlar (nom : tur) va hodisalar.</summary>
            public static string Tarkib(object rasm)
            {
                var b = new System.Text.StringBuilder();
                try
                {
                    for (var t = rasm.GetType(); t != null && t != typeof(object); t = t.BaseType)
                        foreach (var x in t.GetFields(HAMMA | BindingFlags.DeclaredOnly)) b.Append(t.Name + "." + x.Name + " : " + x.FieldType.FullName + "; ");
                    object ch; FieldInfo f; ch = Qiymat(rasm, "panelDraw", x => Vorismi(x, "PanelSaw.PanelCut.OpBoardDraw"), out f);
                    if (ch != null) foreach (var e in ch.GetType().GetEvents(HAMMA)) b.Append("hodisa " + e.Name + " : " + e.EventHandlerType.FullName + "; ");
                }
                catch (Exception x) { b.Append("(xato: " + x.Message + ")"); }
                return b.ToString();
            }
            static object MaydonQiymat(object o, string nom) { var f = Maydon(o.GetType(), nom); return f == null ? null : f.GetValue(o); }

            static bool XossasiBor(object o, string nom)
            {
                for (var t = o.GetType(); t != null; t = t.BaseType) if (t.GetProperty(nom, HAMMA | BindingFlags.DeclaredOnly) != null) return true;
                return false;
            }

            static object Xossa(object o, string nom)
            {
                for (var t = o.GetType(); t != null; t = t.BaseType)
                {
                    var pr = t.GetProperty(nom, HAMMA | BindingFlags.DeclaredOnly);
                    if (pr != null) { try { return pr.GetValue(o, null); } catch { return null; } }
                }
                return null;
            }

            /// <summary>Kesilayotgan polosa (KDT hodisasidan) xaritadagi listda. KDT xaritasi listning NUSXASINI chizishi mumkin
            /// (MulSingleTurnBoardImage: CurrentBoardInfoSCopyList) — obyekt boshqa, shuning uchun qiymat bo'yicha ham solishtiriladi:
            /// qatlam, o'lcham, joy (va id). Topilmasa null.</summary>
            static MiddleBoard PolosaniTop(BoardInfo b, MiddleBoard mb)
            {
                if (b == null || b.MiddleBoardList == null || mb == null) return null;
                if (b.MiddleBoardList.Contains(mb)) return mb;
                const float e = 0.5f;
                foreach (var x in b.MiddleBoardList)
                    if (x != null && x.layer == mb.layer && Math.Abs(x.width - mb.width) < e && Math.Abs(x.length - mb.length) < e
                        && Math.Abs(x.x - mb.x) < e && Math.Abs(x.y - mb.y) < e && (string.IsNullOrEmpty(x.id) || string.IsNullOrEmpty(mb.id) || x.id == mb.id))
                        return x;
                return null;
            }

            /// <summary>KDT holat ranglari: kesilyapti — sariq, kesilgan — yashil (faqat xotirada).</summary>
            public void Ranglar(bool yoq)
            {
                if (rang == null) return;
                var t = rang.GetType();
                var f1 = t.GetField("machiningColor"); var f2 = t.GetField("machinedColor");
                if (f1 == null || f2 == null) return;
                if (!aslBor) { asl1 = (Color)f1.GetValue(rang); asl2 = (Color)f2.GetValue(rang); aslBor = true; }
                f1.SetValue(rang, yoq ? KESILYAPTI : asl1);
                f2.SetValue(rang, yoq ? KESILGAN : asl2);
                try { Panel.Invalidate(); } catch { }
            }

            Graphics G { get { return fGraphic.GetValue(rasm) as Graphics; } }

            BoardInfo ListiniTop(TargetBoard tb)
            {
                BoardInfo b;
                if (egasi.TryGetValue(tb, out b)) return b;
                foreach (var bi in Listlar())
                    if (bi != null && bi.TargetBoardList != null)
                        foreach (var x in bi.TargetBoardList) egasi[x] = bi;
                egasi.TryGetValue(tb, out b);
                return b;
            }

            /// <summary>Panel ko'rsatayotgan listlar: opb dagi BoardInfo ro'yxatlari + plagin hodisalaridan kelganlar.</summary>
            IEnumerable<BoardInfo> Listlar() { return Listlar(false); }

            IEnumerable<BoardInfo> Listlar(bool faqatKdt)
            {
                var r = new List<BoardInfo>();
                try
                {
                    var opb = fOpb == null ? null : fOpb.GetValue(rasm);
                    if (opb != null)
                    {
                        var m = opb.GetType().GetMethod("GetCurrentMachiningBoardList", HAMMA, null, Type.EmptyTypes, null);
                        var v = m != null ? m.Invoke(opb, null) as IEnumerable : null;
                        if (v != null) foreach (var x in v) { var b = x as BoardInfo; if (b != null) r.Add(b); }
                        for (var t = opb.GetType(); t != null && r.Count == 0; t = t.BaseType)
                            foreach (var f in t.GetFields(HAMMA | BindingFlags.DeclaredOnly))
                            {
                                var o = f.GetValue(opb);
                                if (o is BoardInfo) r.Add((BoardInfo)o);
                                else if (o is List<BoardInfo>) r.AddRange((List<BoardInfo>)o);
                            }
                    }
                }
                catch { }
                if (!faqatKdt) r.AddRange(q.plagin.MalumListlar());
                return r;
            }

            public MiddleBoard KeyingiPolosa()
            {
                try
                {
                    var opb = fOpb == null ? null : fOpb.GetValue(rasm);
                    if (opb == null) { BirMarta("Keyingi polosa: xarita opb si bo'sh (" + rasm.GetType().FullName + ")"); return null; }
                    // KDT: OpMidBoardBase.NextMachiMiddleBoard (ochiq). Stanokdagi xaritada opb = OpBoardStruct — u faqat o'ram,
                    // ichida himoyalangan (nomi chalkashtirilgan) OpMidBoardCutEx maydoni bor (stanok 17.12: 4 polosadan 4 tasida aniqlanmadi).
                    object ichki = XossasiBor(opb, "NextMachiMiddleBoard") ? opb : null;
                    if (ichki == null)
                        for (var t = opb.GetType(); t != null && ichki == null; t = t.BaseType)
                            foreach (var f in t.GetFields(HAMMA | BindingFlags.DeclaredOnly))
                            {
                                object v; try { v = f.GetValue(opb); } catch { continue; }
                                if (v != null && XossasiBor(v, "NextMachiMiddleBoard")) { ichki = v; break; }
                            }
                    if (ichki == null) { BirMarta("Keyingi polosa: NextMachiMiddleBoard topilmadi (opb " + opb.GetType().FullName + ")"); return null; }
                    if (!ReferenceEquals(ichki, opb)) BirMarta("Keyingi polosa manbasi: " + opb.GetType().FullName + " ichidagi " + ichki.GetType().FullName + ".NextMachiMiddleBoard");
                    object keyingi = Xossa(ichki, "NextMachiMiddleBoard");
                    if (keyingi == null) { Jurnal.Yoz("Keyingi polosa: KDT NextMachiMiddleBoard = null (IsGetNextItemAheadOfTime=" + Xossa(ichki, "IsGetNextItemAheadOfTime") + ")"); return null; }
                    var list = MaydonQiymat(keyingi, "MachiningMidBoardList") as IList;
                    if (list == null || list.Count == 0) { Jurnal.Yoz("Keyingi polosa: NextMachiMiddleBoard.MachiningMidBoardList bo'sh"); return null; }
                    // KDT qoidasi (OpMidBoardPanel.GetNextMiddleNoHashtableMultiple): midBoardIdWait 0 yoki manfiy — keyingi polosa YO'Q
                    // (0 = butun list). Shu listdagisi (IsNextPanel=false) afzal.
                    object el = null, wait = null, mp = null; int idx = 0;
                    for (int tur = 0; tur < 2 && el == null; tur++)
                        foreach (var e in list)
                        {
                            var w = e == null ? null : MaydonQiymat(e, "waitBoard");
                            if (w == null) continue;
                            int i = (int)MaydonQiymat(w, "midBoardIdWait");
                            var mpx = MaydonQiymat(w, "machPanel");
                            var nx = mpx == null ? null : MaydonQiymat(mpx, "IsNextPanel");
                            bool keyingiListda = nx is bool && (bool)nx;
                            if (i <= 0 || (tur == 0 && keyingiListda)) continue;
                            el = e; wait = w; mp = mpx; idx = i; break;
                        }
                    if (el == null) { Jurnal.Yoz("Keyingi polosa: KDT da keyingi polosa yo'q (midBoardIdWait 0, " + list.Count + " yozuv)"); return null; }
                    int panel = mp == null ? -1 : (int)MaydonQiymat(mp, "panelIdInWork");
                    // polosaning listi — KDT ning o'zi beradi: OpMidBoardGet.GetMachiningCompBoard(MachiningMiddleBoard) (ochiq)
                    BoardInfo b = null; string manba = "GetMachiningCompBoard";
                    try
                    {
                        var gm = ichki.GetType().GetMethod("GetMachiningCompBoard", HAMMA, null, new[] { el.GetType() }, null);
                        if (gm != null) b = gm.Invoke(ichki, new[] { el }) as BoardInfo;
                    }
                    catch { b = null; }
                    if (b == null || b.MiddleBoardList == null || idx < 0 || idx >= b.MiddleBoardList.Count)
                    {
                        manba = "panel indeksi";
                        var listlar = new List<BoardInfo>(Listlar(true));     // faqat shu panelning KDT ro'yxati (boshqa panel bilan adashmasin)
                        if (listlar.Count == 0) return null;
                        b = null;
                        if (panel >= 0 && panel < listlar.Count) b = listlar[panel];
                        if (b == null || b.MiddleBoardList == null || idx < 0 || idx >= b.MiddleBoardList.Count)
                            b = listlar.Find(x => x != null && x.MiddleBoardList != null && idx >= 0 && idx < x.MiddleBoardList.Count);
                    }
                    if (b == null) { Jurnal.Yoz("Keyingi polosa: listi topilmadi (panel " + panel + ", indeks " + idx + ")"); return null; }
                    var mb = b.MiddleBoardList[idx];
                    Jurnal.Yoz("Keyingi polosa: panel " + panel + ", indeks " + idx + ", qatlam " + mb.layer + ", en " + mb.width + ", uzunlik " + mb.length + " (" + manba + ")");
                    return mb;
                }
                catch (Exception x) { Jurnal.Yoz("KeyingiPolosa: " + x.Message); return null; }
            }

            static RectangleF Joy(BoardInfo b, float x, float y, float w, float l)
            {
                // KDT konvensiyasi (OpBoardDraw): en — ekran X, uzunlik — ekran Y, Y oynalangan: L - y - l
                float L = b.MiddleBoardList != null && b.MiddleBoardList.Count > 0 ? b.MiddleBoardList[0].length : 0;
                return new RectangleF(x, L - y - l, w, l);
            }

            // KDT hodisasi: (TargetBoard, ref string) — matnni O'ZGARTIRMAYMIZ. KDT shu detalni to'ldirib, ramka va o'lcham
            // raqamlarini chizib bo'lgan; hodisadan keyin u faqat kod matnini va chiqindi belgisini (pastki o'ng burchakda) yozadi.
            void DetalChizildi(TargetBoard tb, ref string kod)
            {
                try
                {
                    if (!q.soz.Yoqilgan || tb == null) return;
                    var g = G; if (g == null) return;
                    var b = ListiniTop(tb); if (b == null) return;
                    // list transformi — KDT chizib bo'lgach (PanelChizildi) tekstura va o'q shu bilan chiziladi
                    bool birinchi = !matritsa.ContainsKey(b);
                    if (birinchi) matritsa[b] = g.Transform.Clone();
                    if (!q.soz.RangYoqilgan) return;
                    if (birinchi) { try { ListFoni(g, b); } catch (Exception x) { XatoBirMarta("List foni: " + x.Message); } }
                    if (Kesilyapti(b, tb)) { Sariqni(b, tb); return; }         // kesilyapti — KDT sarig'i
                    float s = g.Transform.Elements[0]; if (s <= 0) return;
                    var ishX = ListIshi(b);
                    var xd = Topish(tb, b, ishX);
                    bool omborga = xd != null && xd.Type == "3" && xd.Qoldiq == "ombor";
                    // kesilgan — KDT yashili; omborga qoladigan qoldiq esa kesilgandan KEYIN HAM firuza «OMBORGA» (egasi 18.12:
                    // aks holda operator adashib mijozga berib yuborishi mumkin)
                    if (tb.machined && !omborga) return;
                    var r = Joy(b, tb.x, tb.y, tb.width, tb.length);
                    if (xd != null && xd.Type == "1" && xd.Nostandart)
                    {
                        using (var br = new SolidBrush(NOSTANDART)) g.FillRectangle(br, r);
                        using (var pn = new Pen(Color.FromArgb(0x7C, 0x3A, 0xED), 2f / s)) g.DrawRectangle(pn, r.X, r.Y, r.Width, r.Height);
                    }
                    else if (omborga)
                    {
                        // omborga qoladigan qoldiq — firuza, to'liq; markazida katta qora «OMBORGA» (va qoldiq raqami); kesilgach ham
                        Boya(g, s, r, OMBOR);
                        KattaYozuv(g, s, r, r, "OMBORGA", xd.RemnantNo.Length > 0 ? "№" + xd.RemnantNo : null);
                        Olcham(g, s, b, tb, r);
                    }
                    else if (xd != null && xd.Type == "3" && xd.Qoldiq == "mijoz") { }  // mijozga — KDT rangida qoladi (egasi 17.12)
                    else if (QoldiqListmi(b, ishX))
                    {
                        // ombordan olingan list — hamma kesilmagan detal va chiqindi och jigarrang; list markazida katta qora «OMBORDAN»
                        Boya(g, s, r, QOLDIQ_LIST);
                        var mb0 = b.MiddleBoardList[0];
                        KattaYozuv(g, s, r, new RectangleF(0, 0, mb0.width, mb0.length), "OMBORDAN", null);
                        Olcham(g, s, b, tb, r);
                    }
                }
                catch { }
            }

            /// <summary>Ombordan olingan list: detallar orasidagi KDT list foni ham och jigarrang (egasi: «to'liq bo'yalsin»). Listning
            /// BIRINCHI detali hodisasida — KDT polosa ramkalarini (qizil — kesilayotgan, xaki — keyingi) hali chizmagan; detallar
            /// joyi (Exclude) bo'yalmaydi, shuning uchun KDT ning detal ranglari va yozuvlari tegmaydi.</summary>
            void ListFoni(Graphics g, BoardInfo b)
            {
                float s = g.Transform.Elements[0]; if (s <= 0) return;
                if (b.MiddleBoardList == null || b.MiddleBoardList.Count == 0 || b.TargetBoardList == null) return;
                if (!QoldiqListmi(b, ListIshi(b))) return;
                var mb0 = b.MiddleBoardList[0];
                var list = new RectangleF(0, 0, mb0.width, mb0.length);
                using (var bosh = new Region(list))
                {
                    foreach (var t in b.TargetBoardList.ToArray()) if (t != null) bosh.Exclude(Joy(b, t.x, t.y, t.width, t.length));
                    var eski = g.Clip;
                    try
                    {
                        g.SetClip(bosh, CombineMode.Intersect);
                        using (var br = new SolidBrush(QOLDIQ_LIST)) g.FillRectangle(br, list);
                        KattaYozuvMatn(g, s, list, "OMBORDAN", null);
                    }
                    finally { g.Clip = eski; eski.Dispose(); }
                }
            }

            static void Boya(Graphics g, float s, RectangleF r, Color c)
            {
                using (var br = new SolidBrush(c)) g.FillRectangle(br, r);
                using (var pn = new Pen(Color.Black, 1f / s)) g.DrawRectangle(pn, r.X, r.Y, r.Width, r.Height);
            }

            bool QoldiqListmi(BoardInfo b, IshXml ish)
            {
                bool v;
                if (qoldiqListlar.TryGetValue(b, out v)) return v;
                int p = ish != null && ish.QoldiqList.Count > 0 ? ListPaneliTop(b, ish) : -1;
                v = p > 0 && ish.QoldiqList.Contains(p);
                string olcham;
                if (v && ButunList(b, ish, out olcham))
                {
                    // egasi 18.12: «ombordan» — MX bazasi ro'yxatidagi, omborga qo'yilgan qoldiq bo'lak; u butun list o'lchamida bo'lmaydi
                    v = false;
                    BirMarta("DIQQAT: " + System.IO.Path.GetFileName(ish.Fayl ?? "") + " panel" + p + " «ombordan» (mebelix_qoldiq_list) deb belgilangan, lekin "
                        + olcham + " — butun list o'lchami; list KDT rangida qoladi (sozlama StandartListlar / shu ishdagi oddiy listlar)");
                }
                qoldiqListlar[b] = v;
                return v;
            }

            /// <summary>KDT listi butun (odatiy) list o'lchamidami: sozlamadagi StandartListlar yoki shu ish faylidagi «ombordan» belgisiz
            /// listlar o'lchami (ikkala yo'nalishda, ±1 mm).</summary>
            bool ButunList(BoardInfo b, IshXml ish, out string olcham)
            {
                olcham = "";
                if (b.CompleteBoard == null) return false;
                float L = b.CompleteBoard.length, W = b.CompleteBoard.width;
                olcham = L + "x" + W;
                Func<float, float, bool> mos = (a1, a2) => (Math.Abs(a1 - L) <= 1 && Math.Abs(a2 - W) <= 1) || (Math.Abs(a1 - W) <= 1 && Math.Abs(a2 - L) <= 1);
                foreach (var qism in (q.soz.StandartListlar ?? "").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var ab = qism.ToLowerInvariant().Replace('х', 'x').Replace('*', 'x').Split('x');
                    float a1, a2;
                    if (ab.Length == 2 && float.TryParse(ab[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a1)
                        && float.TryParse(ab[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a2) && mos(a1, a2))
                    { olcham += " (sozlama)"; return true; }
                }
                if (ish != null)
                    foreach (var kv in ish.ListOlcham)
                        if (!ish.QoldiqList.Contains(kv.Key) && mos(kv.Value[0], kv.Value[1])) { olcham += " (shu ishdagi oddiy list panel" + kv.Key + ")"; return true; }
                return false;
            }

            /// <summary>Katta qora yozuv `joy` markazida, faqat `qirqim` (shu detal) ichida chiziladi — list bo'ylab yozuv
            /// detallarga bo'linib chiziladi va har bo'lagidan keyin KDT o'lcham raqamlari ustidan yoziladi.</summary>
            static void KattaYozuv(Graphics g, float s, RectangleF qirqim, RectangleF joy, string matn, string ikkinchi)
            {
                var eski = g.Clip;
                try { g.SetClip(qirqim, CombineMode.Intersect); KattaYozuvMatn(g, s, joy, matn, ikkinchi); }
                finally { g.Clip = eski; eski.Dispose(); }
            }

            static void KattaYozuvMatn(Graphics g, float s, RectangleF joy, string matn, string ikkinchi)
            {
                using (var f0 = new Font("Arial", 100f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var o0 = g.MeasureString(matn, f0);
                    if (o0.Width <= 0 || o0.Height <= 0) return;
                    float em = 100f * Math.Min(joy.Width * 0.62f / o0.Width, joy.Height * (ikkinchi != null ? 0.28f : 0.36f) / o0.Height);
                    em = Math.Min(em, 64f / s);                              // ekranda 64 px dan katta emas
                    if (em * s < 11f) return;                                // juda kichik detal — yozilmaydi
                    using (var f = new Font("Arial", em, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        var o = g.MeasureString(matn, f);
                        float y = joy.Y + (joy.Height - o.Height) / 2 - (ikkinchi != null ? o.Height * 0.3f : 0);
                        g.DrawString(matn, f, Brushes.Black, joy.X + (joy.Width - o.Width) / 2, y);
                        if (ikkinchi != null)
                            using (var f2 = new Font("Arial", em * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel))
                            {
                                var o2 = g.MeasureString(ikkinchi, f2);
                                g.DrawString(ikkinchi, f2, Brushes.Black, joy.X + (joy.Width - o2.Width) / 2, y + o.Height * 0.9f);
                            }
                    }
                }
            }

            /// <summary>KDT o'lcham raqamlari (en, uzunlik) — bo'yoqdan keyin KDT ning o'z DrawRectSize i bilan (KDT dagi kabi
            /// argumentlar); u topilmasa plagin o'zi yozadi.</summary>
            void Olcham(Graphics g, float s, BoardInfo b, TargetBoard tb, RectangleF r)
            {
                var m = OlchamMetodi();
                if (m != null)
                {
                    try { m.Invoke(chizuvchi, new object[] { g, r, tb.width.ToString(), tb.length.ToString(), b.TargetBoardList.Count, false, false }); return; }
                    catch (Exception x) { XatoBirMarta("KDT o'lcham yozuvi (" + m.Name + "): " + (x.InnerException ?? x).Message + " — o'lchamni plagin yozadi"); olchamM = null; }
                }
                float px = Math.Min(13f, Math.Min(r.Width, r.Height) * s / 4f);
                if (px < 7f) return;
                using (var f = new Font("Arial", px / s, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    string en = tb.width.ToString(), uz = tb.length.ToString();
                    var oe = g.MeasureString(en, f);
                    g.DrawString(en, f, Brushes.Black, r.X + (r.Width - oe.Width) / 2, r.Y + 1f / s);
                    var ou = g.MeasureString(uz, f);
                    var eski = g.Transform;
                    try
                    {
                        g.TranslateTransform(r.X + 1f / s, r.Y + (r.Height + ou.Width) / 2);
                        g.RotateTransform(-90);
                        g.DrawString(uz, f, Brushes.Black, 0, 0);
                    }
                    finally { g.Transform = eski; eski.Dispose(); }
                }
            }

            MethodInfo OlchamMetodi()
            {
                if (olchamQidirildi) return olchamM;
                olchamQidirildi = true;
                var tip = new[] { typeof(Graphics), typeof(RectangleF), typeof(string), typeof(string), typeof(int), typeof(bool), typeof(bool) };
                var t = chizuvchi.GetType();
                for (var tt = t; tt != null && olchamM == null; tt = tt.BaseType)
                {
                    var m = tt.GetMethod("DrawRectSize", HAMMA | BindingFlags.DeclaredOnly, null, tip, null);
                    if (m != null && m.ReturnType == typeof(float)) olchamM = m;
                }
                int nomzod = 0;
                if (olchamM == null)
                {
                    // KDT 3.0.2.2 yopiq nomlarni chalkashtirgan — imzo bo'yicha (bitta bo'lsa)
                    MethodInfo yagona = null;
                    for (var tt = t; tt != null; tt = tt.BaseType)
                        foreach (var m in tt.GetMethods(HAMMA | BindingFlags.DeclaredOnly))
                        {
                            if (m.ReturnType != typeof(float)) continue;
                            var ps = m.GetParameters(); if (ps.Length != tip.Length) continue;
                            bool mos = true; for (int i = 0; i < ps.Length && mos; i++) mos = ps[i].ParameterType == tip[i];
                            if (mos) { nomzod++; yagona = m; }
                        }
                    if (nomzod == 1) olchamM = yagona;
                }
                Jurnal.Yoz("KDT o'lcham yozuvi: " + (olchamM != null ? t.Name + "." + olchamM.Name : "topilmadi (" + nomzod + " nomzod) — bo'yalgan detal o'lchamini plagin yozadi"));
                return olchamM;
            }

            /// <summary>Detal SARIQ bo'ldi (KDT uni hozir kesyapti) — plaginga bir marta xabar (Plagin.SariqDetal).
            /// `h.Count` — shu listda ayni paytda sariq turgan detallar soni: 1 bo'lsa aynan shu detal kesilyapti.</summary>
            void Sariqni(BoardInfo b, TargetBoard tb)
            {
                if (tb.machined || q.plagin == null) return;
                try
                {
                    Hashtable h; kesishIdlari.TryGetValue(b, out h);
                    var ishX = ListIshi(b);
                    q.plagin.SariqDetal(tb, Topish(tb, b, ishX), ishX, h != null ? h.Count : 0);
                }
                catch (Exception x) { XatoBirMarta("Sariq: " + (x.InnerException ?? x).Message); }
            }

            bool Kesilyapti(BoardInfo b, TargetBoard tb)
            {
                Hashtable h;
                if (!kesishIdlari.TryGetValue(b, out h)) { h = KesishIdlari(b); kesishIdlari[b] = h; }
                return h != null && tb.id != null && h.ContainsKey(tb.id);
            }

            /// <summary>KDT kesayotgan detallar (xaritada sariq): opb.GetCurrentCutIdHashtableMultiple(listning
            /// GetCurrentMachiningBoardList dagi indeksi) — KDT xaritaning o'zi shu bilan chizadi (MulOpBoardImage.panel1_Paint).</summary>
            Hashtable KesishIdlari(BoardInfo b)
            {
                try
                {
                    var opb = fOpb == null ? null : fOpb.GetValue(rasm);
                    if (opb == null) return null;
                    var t = opb.GetType();
                    var mr = t.GetMethod("GetCurrentMachiningBoardList", HAMMA, null, Type.EmptyTypes, null);
                    var mk = t.GetMethod("GetCurrentCutIdHashtableMultiple", HAMMA, null, new[] { typeof(int) }, null);
                    if (mr == null || mk == null) { BirMarta("Kesilayotgan detallar: " + t.Name + " da GetCurrentCutIdHashtableMultiple yo'q — MebeliX rangi KDT sarig'i ustiga ham chiziladi"); return null; }
                    var ro = mr.Invoke(opb, null) as IList;
                    if (ro == null) return null;
                    int i = ro.IndexOf(b);
                    for (int j = 0; i < 0 && j < ro.Count; j++) { var x = ro[j] as BoardInfo; if (x != null && BirXilList(x, b)) i = j; }
                    if (i < 0) return null;
                    BirMarta("Kesilayotgan detallar: " + t.Name + ".GetCurrentCutIdHashtableMultiple(indeks)");
                    return mk.Invoke(opb, new object[] { i }) as Hashtable;
                }
                catch (Exception x) { XatoBirMarta("Kesilayotgan detallar: " + (x.InnerException ?? x).Message); return null; }
            }

            static bool BirXilList(BoardInfo a, BoardInfo b)
            {
                if (a.CompleteBoard == null || b.CompleteBoard == null || a.CompleteBoard.noSameId != b.CompleteBoard.noSameId) return false;
                if (a.TargetBoardList == null || b.TargetBoardList == null || a.TargetBoardList.Count != b.TargetBoardList.Count) return false;
                if (a.MiddleBoardList == null || b.MiddleBoardList == null || a.MiddleBoardList.Count == 0 || b.MiddleBoardList.Count == 0) return false;
                return Math.Abs(a.MiddleBoardList[0].width - b.MiddleBoardList[0].width) < 0.5f && Math.Abs(a.MiddleBoardList[0].length - b.MiddleBoardList[0].length) < 0.5f;
            }

            /// <summary>Tekstura (egasi 17.12): tekstura — LISTNIKI. Teksturali listdan kesilgan HAR detal teksturali, teksturasi listdan
            /// qanday bichilgan bo'lsa o'sha yo'nalishda qoladi (burib joylashtirilgan detalda ham). Arrachi shu bilan detal tomonini aniqlab
            /// stanokka tiqadi. MX Kroy: list teksturasi list uzunligi (L) bo'ylab; `grain` detal burilmaydi.
            /// Yo'nalish — listdagi teksturali detallardan (ular burilmaydi: bo'yi list teksturasi bo'ylab), ular bo'lmasa listning uzun
            /// tomoni. KDT ning o'z qoidasi (CompleteBoard.width == MiddleBoard[0].width — vertikal) MX Kroy burib yozgan listda
            /// (panel l=1830 w=2750) xato — shuning uchun ishlatilmaydi. 100 mm to'r (list koordinatasida). KDT texture>0 detalga ingichka
            /// kumush chizadi; plagin teksturali listning HAMMA detaliga to'qroq va qalinroq chizadi — KDT chizib bo'lgach.</summary>
            void Teksturalar(Graphics g, Matrix m, BoardInfo b, IshXml ish)
            {
                string rej = (q.soz.TeksturaChiziq ?? "").Trim().ToLowerInvariant();
                if (rej == "ochiq" || b.TargetBoardList == null || b.MiddleBoardList == null || b.MiddleBoardList.Count == 0) return;
                if (rej != "hammasi" && !ListTeksturali(b, ish)) return;        // avto (sukut): faqat teksturali list
                var mb0 = b.MiddleBoardList[0];
                string manba;
                bool tik = ListTik(b, ish, mb0, out manba);
                BirMarta("Tekstura: " + System.IO.Path.GetFileName(ish.Fayl ?? "") + " list " + ListNomi(b, ish) + " (" + mb0.width + "x" + mb0.length + ") — "
                    + (tik ? "vertikal" : "gorizontal") + " (" + manba + ")");
                var e = m.Elements;
                float s = (float)Math.Sqrt(e[0] * e[0] + e[1] * e[1]); if (s <= 0) return;
                var eski = g.Transform; var eskiSilliq = g.SmoothingMode;
                try
                {
                    g.Transform = m; g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pn = new Pen(TEKSTURA, TEKSTURA_PX / s))
                        foreach (var tb in b.TargetBoardList.ToArray())
                        {
                            if (tb == null || tb.width <= 0 || tb.length <= 0) continue;
                            var xd = Topish(tb, b, ish);
                            bool ombor = xd != null && xd.Type == "3" && xd.Qoldiq == "ombor";   // omborga qoladigan qoldiqda ham (egasi 17.12)
                            if (!ombor && (tb.isOffcuts || (xd != null && xd.Type == "3"))) continue;
                            Tekstura(g, pn, mb0, Joy(b, tb.x, tb.y, tb.width, tb.length), tik, s);
                        }
                }
                finally { g.Transform = eski; eski.Dispose(); g.SmoothingMode = eskiSilliq; }
            }

            /// <summary>List teksturalimi: undagi biror detal teksturali (KDT texture / fayl / MES) yoki shu fayldagi xuddi shu
            /// materialning biror detali teksturali (material teksturali — uning hamma listi teksturali).</summary>
            bool ListTeksturali(BoardInfo b, IshXml ish)
            {
                int panel = -1;
                foreach (var tb in b.TargetBoardList.ToArray())
                {
                    if (tb == null || tb.isOffcuts) continue;
                    if (tb.texture > 0) return true;
                    var xd = Topish(tb, b, ish);
                    if (xd == null) continue;
                    if (panel < 0) panel = ListPaneliTop(b, ish);
                    if (q.plagin.Teksturami(tb, xd, ish)) return true;
                }
                string mat;
                if (panel < 0 || !ish.Material.TryGetValue(panel, out mat) || mat.Length == 0) return false;
                foreach (var xd in ish.Detallar.Values)
                {
                    string m2;
                    if (xd.Type == "1" && xd.Panel != panel && ish.Material.TryGetValue(xd.Panel, out m2) && m2 == mat && q.plagin.Teksturami(xd, ish))
                        return true;
                }
                return false;
            }

            /// <summary>List teksturasi xaritada vertikalmi (ekran Y bo'ylab). Teksturali detallar ovozi: nominal bo'yi tb.length ga mos — vertikal,
            /// tb.width ga mos — gorizontal (kvadrat/noma'lum — ovoz bermaydi). Ovoz bo'lmasa — listning uzun tomoni.</summary>
            bool ListTik(BoardInfo b, IshXml ish, MiddleBoard mb0, out string manba)
            {
                int tikOvoz = 0, yotiqOvoz = 0;
                foreach (var tb in b.TargetBoardList.ToArray())
                {
                    if (tb == null || tb.isOffcuts) continue;
                    var xd = Topish(tb, b, ish);
                    if (xd == null || xd.Boy <= 0 || xd.En <= 0 || Math.Abs(xd.Boy - xd.En) < 1f) continue;
                    if (tb.texture <= 0 && !q.plagin.Teksturami(tb, xd, ish)) continue;
                    float tikda = Math.Abs(tb.length - xd.Boy) + Math.Abs(tb.width - xd.En);
                    float yotiqda = Math.Abs(tb.width - xd.Boy) + Math.Abs(tb.length - xd.En);
                    if (tikda + 0.5f < yotiqda) tikOvoz++; else if (yotiqda + 0.5f < tikda) yotiqOvoz++;
                }
                if (tikOvoz != yotiqOvoz) { manba = "teksturali detallar " + tikOvoz + ":" + yotiqOvoz; return tikOvoz > yotiqOvoz; }
                manba = "listning uzun tomoni";
                return mb0.length >= mb0.width;
            }

            string ListNomi(BoardInfo b, IshXml ish)
            {
                int p = ListPaneliTop(b, ish);
                return p > 0 ? "panel" + p : "?";
            }

            // ---- KDT detali -> XML detal (id ga ishonilmaydi, IshXml.Top) va listning XML paneli (ko'pchilik ovozi), keshlangan
            readonly Dictionary<BoardInfo, KeyValuePair<IshXml, int>> panelKesh = new Dictionary<BoardInfo, KeyValuePair<IshXml, int>>();
            readonly Dictionary<BoardInfo, string> faylKesh = new Dictionary<BoardInfo, string>();

            /// <summary>Shu KDT listining ish fayli — listning o'zidan (CompleteBoard), bo'lmasa plaginning IshFayli (zaxira).
            /// 0.2.3 (stanok 17.12): import qilingan yangi ish kesish boshlanmasdan ham o'z fayli bilan bo'yaladi.</summary>
            IshXml ListIshi(BoardInfo b)
            {
                string f;
                if (b == null || !faylKesh.TryGetValue(b, out f))
                {
                    f = Plagin.ListFayli(b);
                    if (b != null) { if (faylKesh.Count > 200) faylKesh.Clear(); faylKesh[b] = f; }
                    if (f.Length > 0) q.plagin.XaritadanFayl(f);
                }
                return IshXml.Ol(f.Length > 0 ? f : q.plagin.IshFayli);
            }

            int ListPaneliTop(BoardInfo b, IshXml ish)
            {
                if (b == null || b.TargetBoardList == null || ish == null) return -1;
                KeyValuePair<IshXml, int> kp;
                if (panelKesh.TryGetValue(b, out kp) && ReferenceEquals(kp.Key, ish)) return kp.Value;
                int topildi, jami;
                int p = ish.KopchilikPaneli(b.TargetBoardList.ToArray(), out topildi, out jami);
                if (panelKesh.Count > 200) panelKesh.Clear();
                panelKesh[b] = new KeyValuePair<IshXml, int>(ish, p);
                Diagnostika(b, ish, p, topildi, jami);
                return p;
            }

            /// <summary>KDT detali -> XML detal. Ish fayli listga mos kelmasa (panel -1) — null: rang/tekstura berilmaydi.</summary>
            XmlDetal Topish(TargetBoard tb, BoardInfo b, IshXml ish)
            {
                if (ish == null) return null;
                int p = ListPaneliTop(b, ish);
                if (p <= 0) return null;
                string u;
                return ish.Top(tb, p, out u);
            }

            /// <summary>Bir martalik (fayl × list) bog'lash diagnostikasi: har KDT detali — id, o'lcham, ProcessInfo, id bo'yicha XML detal
            /// va yakuniy bog'lash. Stanokda TargetBoard.id XML id ga teng emasligi aniqlangach (17.12) qo'shildi.</summary>
            void Diagnostika(BoardInfo b, IshXml ish, int panel, int topildi, int jami)
            {
                try
                {
                    var tbs = b.TargetBoardList.ToArray();
                    string kalit = "BOG " + ish.Fayl + " " + ish.Vaqt.Ticks + " " + tbs.Length + " " + (tbs.Length > 0 && tbs[0] != null ? tbs[0].id : "")
                        + " " + (b.CompleteBoard != null ? b.CompleteBoard.length + "x" + b.CompleteBoard.width : "");
                    lock (yozilganXato) { if (yozilganXato.Count > 2000) yozilganXato.Clear(); if (!yozilganXato.Add(kalit)) return; }
                    var sb = new System.Text.StringBuilder();
                    int idMos = 0, kodMos = 0, yoq = 0;
                    foreach (var tb in tbs)
                    {
                        if (tb == null) continue;
                        string u; var x = ish.Top(tb, panel, out u);
                        if (x == null) yoq++; else if (u == "id") idMos++; else kodMos++;
                        if (sb.Length > 12000) continue;
                        var pi = tb.thirdPartyPrint; var xi = ish.Detal(tb.id);
                        sb.Append("\r\n  tb ").Append(tb.id).Append(" ").Append(tb.x).Append(",").Append(tb.y).Append(" ").Append(tb.width).Append("x").Append(tb.length)
                          .Append(tb.isOffcuts ? " qoldiq" : "").Append(tb.texture > 0 ? " tex" : "")
                          .Append(" | PI ").Append(pi == null ? "yo'q" : "pc=" + pi.printCode + " kod=" + pi.p_code + " PanelNo=" + pi.PanelNo + " Out=" + pi.OutNo + " Prod=" + pi.ProductNo + " cut=" + pi.cutLength + "x" + pi.cutWidth)
                          .Append(" | id-> ").Append(xi == null ? "yo'q" : xi.Id + "/panel" + xi.Panel + "/t" + xi.Type + "/pc" + xi.PrintCode + "/L" + xi.Label + "/" + xi.Cut + "x" + xi.PolosaEni)
                          .Append(" | => ").Append(x == null ? "YO'Q" : x.Id + "/panel" + x.Panel + "/pc" + x.PrintCode + "/L" + x.Label + (x.Nostandart ? "/nostd" : "") + (x.Tekstura ? "/tex" : ""))
                          .Append(" (").Append(u).Append(")");
                    }
                    string lf = Plagin.ListFayli(b);
                    if (panel <= 0 && jami > 0)
                        Jurnal.Yoz("DIQQAT: ish fayli shu KDT listiga MOS EMAS (" + topildi + "/" + jami + " detal topildi) — rang, tekstura va chek labeli berilmaydi. Fayl: "
                            + (ish.Fayl.Length > 0 ? ish.Fayl : "yo'q") + "; listdagi yo'l: " + (b.CompleteBoard != null ? b.CompleteBoard.folderName + " | " + b.CompleteBoard.fileName : "?"));
                    Jurnal.Yoz("Bog'lash diagnostikasi: " + (ish.Fayl.Length > 0 ? ish.Fayl : "(ish fayli yo'q)") + (lf.Length > 0 ? " [listdan]" : " [zaxira: IshFayli]") + ", KDT listi "
                        + (b.CompleteBoard != null ? b.CompleteBoard.length + "x" + b.CompleteBoard.width + " noSameId=" + b.CompleteBoard.noSameId : "?")
                        + ", " + tbs.Length + " detal -> XML panel" + panel + "; id bo'yicha mos " + idMos + ", kod+o'lcham " + kodMos + ", topilmadi " + yoq + sb);
                }
                catch (Exception x) { BirMarta("Bog'lash diagnostikasi: " + x.Message); }
            }

            static readonly HashSet<string> yozilganXato = new HashSet<string>();
            static void XatoBirMarta(string x) { BirMarta(x); }
            static void BirMarta(string x) { lock (yozilganXato) { if (yozilganXato.Count > 2000) yozilganXato.Clear(); if (yozilganXato.Add(x)) Jurnal.Yoz(x); } }

            /// <summary>100 mm to'r (list koordinatasida — qo'shni detallarda chiziq davom etadi). 100 mm dan tor detalga to'r chizig'i
            /// tushmasa — o'rtasidan bitta. Chiziq uzluksiz, ingichka va biroz to'lqinli (egasi: detal chetidagi ajratish chiziqlariga
            /// o'xshamasin, shtrix emas).</summary>
            static void Tekstura(Graphics g, Pen pn, MiddleBoard mb0, RectangleF r, bool tik, float s)
            {
                bool chizildi = false;
                if (tik)
                {
                    for (int k = 100; k < mb0.width; k += 100)
                        if (r.X + 3f / s < k && k < r.Right - 3f / s) { Tolqin(g, pn, k, r.Y, r.Bottom, true, s); chizildi = true; }
                    if (!chizildi) Tolqin(g, pn, r.X + r.Width / 2, r.Y, r.Bottom, true, s);
                }
                else
                {
                    for (int k = 100; k < mb0.length; k += 100)
                        if (r.Y + 3f / s < k && k < r.Bottom - 3f / s) { Tolqin(g, pn, k, r.X, r.Right, false, s); chizildi = true; }
                    if (!chizildi) Tolqin(g, pn, r.Y + r.Height / 2, r.X, r.Right, false, s);
                }
            }

            /// <summary>To'lqinli chiziq: o'q bo'ylab (tik — Y, aks holda X) a dan b gacha, o'qdan chetlanish sinus. Faza list koordinatasida
            /// (qo'shni detallarda to'lqin bir-biriga ulanadi). Uchlari detal chetidan 2 px ichkarida.</summary>
            static void Tolqin(Graphics g, Pen pn, float k, float a, float b, bool tik, float s)
            {
                float ch = 2f / s; a += ch; b -= ch;
                if (b - a < 4f / s) return;
                float amp = TOLQIN_A_PX / s, uz = TOLQIN_L_PX / s, qadam = uz / 8f;
                int n = Math.Min(4000, (int)Math.Ceiling((b - a) / qadam)) + 1;
                var p = new PointF[n];
                for (int i = 0; i < n; i++)
                {
                    float t = Math.Min(b, a + i * qadam);
                    float d = amp * (float)Math.Sin(2 * Math.PI * t / uz);
                    p[i] = tik ? new PointF(k + d, t) : new PointF(t, k + d);
                }
                g.DrawLines(pn, p);
            }

            static void Yozuv(Graphics g, float s, RectangleF r, string matn, Color c)
            {
                float px = Math.Min(16f, Math.Min(r.Width, r.Height) * s / 3f);
                if (px < 7) return;
                using (var f = new Font("Arial", px / s, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var br = new SolidBrush(c))
                using (var fon = new SolidBrush(Color.FromArgb(200, Color.White)))
                {
                    var o = g.MeasureString(matn, f);
                    var p = new PointF(r.X + (r.Width - o.Width) / 2, r.Y + r.Height - o.Height - 2f / s);
                    g.FillRectangle(fon, p.X, p.Y, o.Width, o.Height);
                    g.DrawString(matn, f, br, p);
                }
            }

            // KDT chizib bo'lgach (identity transform): ombor qoldig'i listi ramkasi va tiqish tomoni o'qi
            public void PanelChizildi(object o, PaintEventArgs e)
            {
                try
                {
                    if (!q.soz.Yoqilgan) { matritsa.Clear(); egasi.Clear(); kesishIdlari.Clear(); qoldiqListlar.Clear(); return; }
                    var g = e.Graphics;
                    var oqlar = Rectangle.Empty;
                    foreach (var kv in matritsa)
                    {
                        var b = kv.Key; var m = kv.Value;
                        var ish = ListIshi(b);
                        if (b.MiddleBoardList == null || b.MiddleBoardList.Count == 0) continue;
                        var mb0 = b.MiddleBoardList[0];
                        try { Teksturalar(g, m, b, ish); } catch (Exception x) { XatoBirMarta("Tekstura: " + x.Message); }
                        try
                        {
                            bool tx = ListTeksturali(b, ish);
                            var cbx = b.CompleteBoard;
                            q.JoriyListMatni = "Текстура: " + (tx ? "есть" : ListPaneliTop(b, ish) > 0 ? "нет" : "—")
                                + (cbx != null && !string.IsNullOrEmpty(cbx.material) ? "   ·   " + cbx.material.Trim() + (cbx.thickness > 0 ? "  " + cbx.thickness + " мм" : "") : "");
                        }
                        catch { }
                        // kesilayotgan polosa — arraga tiqiladigan tomon
                        if (q.soz.KorsatkichYoqilgan)
                        {
                            var pol = q.plagin.KesilayotganPolosalar();
                            int topildi = 0;
                            foreach (var mb in pol)
                            {
                                var bm = PolosaniTop(b, mb);
                                if (bm != null) { topildi++; oqlar = Rectangle.Union(oqlar, Oq(g, m, b, bm)); }
                            }
                            if (topildi == 0 && pol.Count > 0 && matritsa.Count == 1)
                                BirMarta("O'q: kesilayotgan polosa(lar) xaritadagi listda topilmadi — " + string.Join("; ", pol.ConvertAll(mb => "qatlam " + mb.layer + " " + mb.width + "x" + mb.length
                                    + " x " + mb.x + " y " + mb.y + " id " + mb.id).ToArray()) + " (list " + (b.CompleteBoard != null ? b.CompleteBoard.length + "x" + b.CompleteBoard.width : "?") + ")");
                        }
                    }
                    if (!oqlar.IsEmpty) oqJoyi = oqlar;
                    foreach (var m in matritsa.Values) m.Dispose();
                    matritsa.Clear(); egasi.Clear(); kesishIdlari.Clear(); qoldiqListlar.Clear();
                }
                catch { }
            }

            object ListPaneli(BoardInfo b, IshXml ish)
            {
                if (b.TargetBoardList == null) return null;
                int p = ListPaneliTop(b, ish);
                return p > 0 ? (object)p : null;
            }

            static PointF[] Nuqtalar(Matrix m, RectangleF r)
            {
                var p = new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) };
                m.TransformPoints(p);
                return p;
            }

            /// <summary>Tiqish tomoni: KDT uchburchagi bilan bir qoida — toq qatlam: yuqori qirra, juft: o'ng qirra.
            /// O'q uchburchak qarshisida, list chegarasidan tashqarida turadi (uni yopmaydi). Qaytaradi: chizilgan joy (ekran px).</summary>
            Rectangle Oq(Graphics g, Matrix m, BoardInfo b, MiddleBoard mb)
            {
                // KDT (OpBoardDraw.OneMiddleBoard): juft qatlamda polosa yotiq — eni ekran Y, uzunligi ekran X
                bool juft = mb.layer % 2 == 0;
                var p = Nuqtalar(m, juft ? Joy(b, mb.x, mb.y, mb.length, mb.width) : Joy(b, mb.x, mb.y, mb.width, mb.length));    // 0 chap-yuqori, 1 o'ng-yuqori, 2 o'ng-past, 3 chap-past
                bool tepa = mb.layer % 2 == 1;
                PointF uch; float dx, dy;                                         // o'q uchi va yo'nalishi (ichkariga)
                // KDT uchburchagi qirraning o'rtasida, list ICHIDA; bizning o'q o'sha nuqtada, list TASHQARISIDA — ustma-ust tushmaydi
                if (tepa) { uch = new PointF((p[0].X + p[1].X) / 2, Math.Min(p[0].Y, p[1].Y) - 3); dx = 0; dy = 1; }
                else { uch = new PointF(Math.Max(p[1].X, p[2].X) + 3, (p[1].Y + p[2].Y) / 2); dx = -1; dy = 0; }
                const float U = 26, E = 11;                                       // o'q uzunligi va yarim eni
                float bx = uch.X - dx * U, by = uch.Y - dy * U;                   // o'q dumi (tashqarida)
                var poly = new[]
                {
                    uch,
                    new PointF(bx + dy * E - dx * 0, by - dx * E),
                    new PointF(bx - dy * E, by + dx * E),
                };
                var joy = Rectangle.Round(RectangleF.FromLTRB(Math.Min(uch.X, bx) - E - 4, Math.Min(uch.Y, by) - E - 4, Math.Max(uch.X, bx) + E + 4, Math.Max(uch.Y, by) + E + 4));
                if (q.Yonib)
                {
                    using (var br = new SolidBrush(Color.FromArgb(255, 200, 0))) g.FillPolygon(br, poly);
                    using (var pn = new Pen(Color.Black, 2)) g.DrawPolygon(pn, poly);
                }
                return joy;
            }

            public void OqniYangila()
            {
                try { if (!oqJoyi.IsEmpty && q.soz.KorsatkichYoqilgan) Panel.Invalidate(oqJoyi); } catch { }
            }
        }
    }
}
