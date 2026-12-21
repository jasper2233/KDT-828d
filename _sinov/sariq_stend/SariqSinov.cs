// SARIQ stendi (2026-12-21): plagin 0.2.8 / 0.2.9 — detal KDT xaritasida sariq bo'lganda skan va chek (Diyor 20.12),
// yashilda takror yo'qligi. KDT ning o'z kutubxonalari (XML o'quvchi, OpBoardDraw), KDT asosiy dasturi ishga tushirilmaydi.
// MES manzili yopiq port (127.0.0.1:9) — hech qanday so'rov tashqariga chiqmaydi, skanlar plagin navbatida qoladi.
// Ssenariylar (1-argument):
//   A — sariq (bitta detal) -> yashil; arrachi MES da
//   B — sariq -> arrachi smenani yopdi -> yashil (ChekLokal=1)
//   C — sariq -> kesish to'xtatildi (list tugamadi) -> BOSHQA ish, SHU id li detal yashil
//   D — MES o'chiq, ChekLokal=1: sariq -> yashil (eski yo'l o'zgarmaganmi)
//   E — ikki detal birdan sariq (sariq_soni 2) -> ikkalasi yashil
using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.IO;
using System.Linq; using System.Reflection; using System.Windows.Forms; using PanelSaw.Base; using PanelSaw.PanelCut;
using System.Web.Script.Serialization;

class SMachPanel { public int panelIdInWork; }
class SWait { public int midBoardIdWait; public SMachPanel machPanel = new SMachPanel(); }
class SMach { public SWait waitBoard = new SWait(); }
class SCur { public List<SMach> MachiningMidBoardList = new List<SMach> { new SMach() }; }
class SOpb { public List<BoardInfo> Boards; public SCur Next = new SCur();
  public SCur NextMachiMiddleBoard { get { return Next; } }
  public bool IsGetNextItemAheadOfTime { get { return true; } }
  public List<BoardInfo> GetCurrentMachiningBoardList() { return Boards; }
  public BoardInfo GetMachiningCompBoard(SMach m) { return Boards == null || Boards.Count == 0 ? null : Boards[0]; } }
class SStruct { protected SOpb zQ4r = new SOpb(); public SOpb Ichki { get { return zQ4r; } } public Hashtable Kesish;
  public List<BoardInfo> GetCurrentMachiningBoardList() { return zQ4r.Boards; }
  public Hashtable GetCurrentCutIdHashtableMultiple(int panelno) { return Kesish ?? new Hashtable(); } }
class SinovRasm : IOpBoardImage {
  SStruct kP8xQ = new SStruct();
  OpBoardDraw hQ3wZ;
  public SOpb Opb { get { return kP8xQ.Ichki; } }
  public BoardInfo Board; public Hashtable Joriy = new Hashtable(), Kesish = new Hashtable(), Keyingi = new Hashtable();
  public SinovRasm(Panel p, PanelColorSetting rang) : base(p) { hQ3wZ = new OpBoardDraw("Arial", rang, 0, false); kP8xQ.Kesish = Kesish; }
  protected override void panel1_Paint(object s, PaintEventArgs e) {
    base.panel1_Paint(s, e);
    var f = typeof(IOpBoardImage).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).First(x => x.FieldType == typeof(Graphics));
    var g = (Graphics)f.GetValue(this);
    hQ3wZ.DrawPanelImage(ref g, ((Panel)s).Size, Board, Joriy, Kesish, Keyingi, false, false, false, false, false);
  }
}
static class P {
  static string baza, Log, chekPapka;
  static void Y(string s) { File.AppendAllText(Log, DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n"); }
  static object Maydon(object o, string nom) {
    for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(nom, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); if (f != null) return f.GetValue(o); }
    throw new Exception("maydon yo'q: " + nom);
  }
  static void Faol(object plagin, bool v) { var mes = Maydon(plagin, "Mes"); mes.GetType().GetField("Faol").SetValue(mes, v); Y("Mes.Faol = " + v); }
  static List<string> Navbat(object plagin) {
    var q = (IEnumerable)Maydon(Maydon(plagin, "Mes"), "navbat"); var r = new List<string>();
    lock (Maydon(Maydon(plagin, "Mes"), "qulf")) foreach (string[] j in q) r.Add(Path.GetFileName(j[0]) + "#label" + j[1]);
    return r;
  }
  static List<Dictionary<string, object>> IshJurnali() {
    var js = new JavaScriptSerializer(); var r = new List<Dictionary<string, object>>();
    var d = Path.Combine(baza, "plugin_mebelix", "malumot", "jurnal"); if (!Directory.Exists(d)) return r;
    foreach (var f in Directory.GetFiles(d, "ish_*.jsonl"))
      foreach (var q in File.ReadAllLines(f)) { if (q.Trim().Length == 0) continue;
        var t = (Dictionary<string, object>)js.DeserializeObject(q); r.Add((Dictionary<string, object>)js.DeserializeObject((string)t["m"])); }
    return r;
  }
  static string Q(Dictionary<string, object> y, string k) { object v; return y.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : "-"; }
  static void Holat(object plagin, string bosqich) {
    var nav = Navbat(plagin);
    var jr = IshJurnali().Where(y => Q(y, "tur") == "sariq" || Q(y, "tur") == "detal").ToList();
    int png = Directory.Exists(chekPapka) ? Directory.GetFiles(chekPapka, "*.png").Length : 0;
    Y("== " + bosqich + ": MES navbati " + nav.Count + " [" + string.Join(", ", nav) + "], stanok cheki (PNG) " + png);
    foreach (var y in jr) Y("   jurnal " + Q(y, "tur") + ": detal_id " + Q(y, "detal_id") + ", label " + Q(y, "label") + ", fayl " + Q(y, "fayl")
      + (Q(y, "tur") == "sariq" ? ", sariq_soni " + Q(y, "sariq_soni") : ", skan " + Q(y, "skan") + ", chek " + Q(y, "chek")));
    Y("NATIJA " + bosqich + " navbat=" + nav.Count + " png=" + png + " sariq=" + jr.Count(y => Q(y, "tur") == "sariq")
      + " detal=" + jr.Count(y => Q(y, "tur") == "detal") + " detal_skan=" + string.Join("/", jr.Where(y => Q(y, "tur") == "detal").Select(y => Q(y, "skan"))));
  }
  static List<BoardInfo> Oqi(string fn) {
    var imp = Assembly.LoadFrom(Path.Combine(baza, "PanelSaw.Import.dll"));
    var clT = imp.GetType("PanelSaw.Import.CustomLabelClass"); var cl = Activator.CreateInstance(clT);
    var rdT = imp.GetType("PanelSaw.Import.FileReadXml");
    var m = rdT.GetMethods().First(x => x.Name == "ReadXml" && x.GetParameters().Length == 10);
    var setT = imp.GetType("PanelSaw.Import.ProductTableSettings");
    object[] ar0 = { new List<BoardInfo>(), 0, Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Path.Combine(baza, "ish", fn), true };
    m.Invoke(Activator.CreateInstance(rdT, cl), ar0); return (List<BoardInfo>)ar0[0];
  }
  [STAThread] static void Main(string[] a) {
    string ss = a.Length > 0 ? a[0] : "A";
    baza = AppDomain.CurrentDomain.BaseDirectory; Log = Path.Combine(baza, "sariq_" + ss + ".log"); chekPapka = Path.Combine(baza, "chek_" + ss);
    File.Delete(Log);
    System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
    try {
      // toza holat: plagin ma'lumoti (ish jurnali, MES navbati), chek papkasi, sozlama
      var mal = Path.Combine(baza, "plugin_mebelix", "malumot"); if (Directory.Exists(mal)) Directory.Delete(mal, true);
      if (Directory.Exists(chekPapka)) Directory.Delete(chekPapka, true); Directory.CreateDirectory(chekPapka);
      File.WriteAllText(Path.Combine(baza, "plugin_mebelix", "mebelix_kdt.ini"),
        "Yoqilgan=1\r\nRangYoqilgan=1\r\nBosimYoqilgan=0\r\nArraYoqilgan=0\r\nKorsatkichYoqilgan=0\r\nBosimKarta=0\r\nReleCom=COM250\r\n" +
        "MesYoqilgan=" + (ss == "D" ? "0" : "1") + "\r\nMesUrl=http://127.0.0.1:9\r\nMesToken=sinov-token\r\nMesChek=1\r\n" +
        "ChekLokal=1\r\nChekPrinter=png:" + chekPapka + "\r\nStanokNomi=KDT-1\r\n");
      var mgr = new ProcessCallbackManager(Path.Combine(baza, "plugin_mebelix"));
      mgr.LoadPlugins();
      var cb = (IProcessCallback)typeof(ProcessCallbackManager).GetField("_callback", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(mgr);
      var ver = cb.GetType().Assembly.GetName().Version;
      Y("Ssenariy " + ss + ", plagin " + cb.GetType().FullName + " " + ver);
      var boards = Oqi("1308 Diyor LDSP Djekson tyomniy.xml");
      var board = boards[0];
      var tbs = board.TargetBoardList.Where(t => !t.isOffcuts).ToList();
      var tb = tbs[3]; var tb2 = tbs[4];
      Y("1308 list 0: " + board.TargetBoardList.Count + " detal; sariq detal id " + tb.id + " (" + tb.width + "x" + tb.length + ")" + (ss == "E" ? ", ikkinchisi " + tb2.id : ""));

      var f = new Form { Name = "OperationForm", Text = "KDT_PreSize (stend) - KS828D", ClientSize = new Size(760, 760), StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
      var ts = new ToolStrip { Name = "ToolStrip1" }; ts.Items.Add(new ToolStripButton("Войти")); f.Controls.Add(ts);
      var p = new Panel { Location = new Point(10, 40), Size = new Size(690, 700), BackColor = Color.White, Name = "pnlCutPanel0" }; f.Controls.Add(p);
      var r = new SinovRasm(p, new PanelColorSetting()) { Board = board };
      r.Opb.Boards = new List<BoardInfo> { board };
      object plagin = null;
      f.Shown += (o, e) => {
        cb.OnLargeBoardStarted(new List<BoardInfo> { board });
        plagin = cb;
        if (ss != "D") Faol(plagin, true);
        int n = 0; var t = new Timer { Interval = 700 };
        t.Tick += (o2, e2) => {
          n++;
          try {
            if (n == 4) { r.Kesish[tb.id] = 1; if (ss == "E") r.Kesish[tb2.id] = 1; Y("SARIQ: " + string.Join(",", r.Kesish.Keys.Cast<object>())); p.Invalidate(); }
            if (n == 5) p.Invalidate();                                            // qayta chizish — yozuv takrorlanmasin
            if (n == 6) { Holat(plagin, "sariqdan keyin"); if (ss == "B") Faol(plagin, false); }
            if (n == 7 && ss != "C") {
              var kes = ss == "E" ? new List<TargetBoard> { tb, tb2 } : new List<TargetBoard> { tb };
              foreach (var x in kes) { x.machined = true; r.Kesish.Remove(x.id); }
              Y("YASHIL: OnFinishedProductCut(" + string.Join(",", kes.Select(x => x.id)) + ")"); cb.OnFinishedProductCut(kes); p.Invalidate();
            }
            if (n == 7 && ss == "C") {
              // kesish to'xtatildi: OnLargeBoardFinished KELMAYDI. Operator boshqa ishni yuklaydi (1345), xaritada uning listi
              r.Kesish.Clear();
              var b2 = Oqi("1345 Farhod 70 90 LDSP KASHMIR SHAGREN.xml")[0];
              var t2 = b2.TargetBoardList.Where(x => !x.isOffcuts).Skip(2).First();
              Y("TO'XTATILDI; yangi ish 1345, detal " + t2.id + " (" + t2.width + "x" + t2.length + ") id si " + tb.id + " qilinadi (KDT id larni o'zi beradi)");
              t2.id = tb.id; tb2 = t2;
              r.Board = b2; r.Opb.Boards = new List<BoardInfo> { b2 };
              cb.OnLargeBoardStarted(new List<BoardInfo> { b2 }); p.Invalidate();
            }
            if (n == 9 && ss == "C") { tb2.machined = true; Y("YASHIL (1345): OnFinishedProductCut(" + tb2.id + ")"); cb.OnFinishedProductCut(new List<TargetBoard> { tb2 }); p.Invalidate(); }
            if (n == 11) { Holat(plagin, "yashildan keyin"); t.Stop(); f.Close(); }
          } catch (Exception x) { Y("XATO: " + x); t.Stop(); f.Close(); }
        };
        t.Start();
      };
      Application.Run(f);
    } catch (Exception x) { Y("XATO: " + x); }
    Environment.Exit(0);       // plagin fon oqimlari (MES aylanasi) stendni ushlab turmasin
  }
}
