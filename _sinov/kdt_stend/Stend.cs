// MebeliX plagini sinov stendi: KDT ning o'z kutubxonalari (zaxira nusxasi) bilan — plagin yuklovchi, XML o'quvchi,
// xarita chizuvchi. KDT asosiy dasturi ishga tushirilmaydi.
using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.IO;
using System.Linq; using System.Reflection; using System.Windows.Forms; using PanelSaw.Base; using PanelSaw.PanelCut;

// KDT ning OpMidBoardBase tuzilmasini taqlid (faqat nomlar: NextMachiMiddleBoard.MachiningMidBoardList[0].waitBoard)
class SMachPanel { public int panelIdInWork; }
class SWait { public int midBoardIdWait; public SMachPanel machPanel = new SMachPanel(); }
class SMach { public SWait waitBoard = new SWait(); }
class SCur { public List<SMach> MachiningMidBoardList = new List<SMach> { new SMach() }; }
class SOpb { public List<BoardInfo> Boards; public SCur Next = new SCur();
  public SCur NextMachiMiddleBoard { get { return Next; } }
  public List<BoardInfo> GetCurrentMachiningBoardList() { return Boards; } }
class SinovRasm : IOpBoardImage {
  public SOpb opb = new SOpb();
  OpBoardDraw panelDraw; public BoardInfo Board; public Hashtable Joriy = new Hashtable(), Kesish = new Hashtable(), Keyingi = new Hashtable();
  public SinovRasm(Panel p, PanelColorSetting rang) : base(p) { panelDraw = new OpBoardDraw("Arial", rang, 0, false); }
  protected override void panel1_Paint(object s, PaintEventArgs e) {
    base.panel1_Paint(s, e);
    var f = typeof(IOpBoardImage).GetField("graphic", BindingFlags.Instance | BindingFlags.NonPublic);
    var g = (Graphics)f.GetValue(this);
    panelDraw.DrawPanelImage(ref g, ((Panel)s).Size, Board, Joriy, Kesish, Keyingi, false, false, false, false, false);
  }
}
static class P {
  static string Log = "stend.log";
  static void Y(string s) { File.AppendAllText(Log, DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n"); }
  [STAThread] static void Main(string[] a) {
    File.Delete(Log);
    System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
    string baza = AppDomain.CurrentDomain.BaseDirectory;
    try {
      var mgr = new ProcessCallbackManager(Path.Combine(baza, "plugin_mebelix"));
      mgr.LoadPlugins();
      var cb = (IProcessCallback)typeof(ProcessCallbackManager).GetField("_callback", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(mgr);
      Y("KDT plagin yuklovchisi -> " + cb.GetType().FullName);
      // KDT XML o'quvchisi
      var imp = Assembly.LoadFrom(Path.Combine(baza, "PanelSaw.Import.dll"));
      var clT = imp.GetType("PanelSaw.Import.CustomLabelClass"); var cl = Activator.CreateInstance(clT);
      var rdT = imp.GetType("PanelSaw.Import.FileReadXml"); var rd = Activator.CreateInstance(rdT, cl);
      var m = rdT.GetMethods().First(x => x.Name == "ReadXml" && x.GetParameters().Length == 10);
      var setT = imp.GetType("PanelSaw.Import.ProductTableSettings");
      object[] ar = { new List<BoardInfo>(), 0, Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Path.Combine(baza, "ish", a.Length > 0 ? a[0] : "1343 Sarvar test.xml"), true };
      m.Invoke(rd, ar);
      var boards = (List<BoardInfo>)ar[0];
      Y("ReadXml(10) -> " + boards.Count + " list, boardNum=" + ar[1]);
      if (boards.Count == 0) {
        var m2 = rdT.GetMethods().First(x => x.Name == "ReadXml" && x.GetParameters().Length == 13);
        var doc = new System.Xml.XmlDocument(); doc.Load((string)ar[8]);
        object[] ar2 = { new List<BoardInfo>(), 0, Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), doc, ar[8], true, 0, false };
        m2.Invoke(rd, ar2); boards = (List<BoardInfo>)ar2[0]; Y("ReadXml(13) -> " + boards.Count);
      }
      Y("O'qildi: " + boards.Count + " list; 1-list fayli: " + boards[0].CompleteBoard.folderName + " | " + boards[0].CompleteBoard.fileName);
      var f = new Form { Name = "OperationForm", Text = "KDT_PreSize (stend) - KS828D", ClientSize = new Size(1420, 760), StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
      var ts = new ToolStrip { Name = "ToolStrip1" }; ts.Items.Add(new ToolStripButton("Войти")); ts.Items.Add(new ToolStripButton("Параметры настройки"));
      var rang = new PanelColorSetting();
      int[] tanlov = { 0, boards.FindIndex(b => b.TargetBoardList.Exists(t => t.isOffcuts)) };
      Y("Listlar: " + string.Join(",", tanlov));
      var rasmlar = new List<SinovRasm>();
      for (int k = 0; k < 2; k++) {
        var p = new Panel { Location = new Point(10 + k * 705, 40), Size = new Size(690, 700), BackColor = Color.White, Name = "pnlCutPanel" + k };
        f.Controls.Add(p);
        var r = new SinovRasm(p, rang) { Board = boards[Math.Max(0, tanlov[k])] };
        var tbs = r.Board.TargetBoardList.Where(t => !t.isOffcuts).ToList();
        for (int i = 0; i < 3 && i < tbs.Count; i++) tbs[i].machined = true;             // birinchi uchdan biri — kesilgan
        if (tbs.Count > 3) r.Kesish[tbs[3].id] = 1;           // bittasi — kesilyapti
        r.Joriy[1] = 1;                                                                 // 2-polosa — joriy (KDT qizil uchburchagi)
        rasmlar.Add(r);
      }
      var eni = new TextBox { Name = "tbxCutWidth", Text = "1830", Location = new Point(1300, 5), Width = 60 }; f.Controls.Add(eni);
      var jami = new TextBox { Name = "tbxAllCutLenght", Text = "1850.0", Location = new Point(1220, 5), Width = 70 }; f.Controls.Add(jami);
      var pz = new Panel { Name = "btnScoringSaw", BackColor = Color.IndianRed, Location = new Point(1180, 5), Size = new Size(30, 20) }; f.Controls.Add(pz);
      f.Controls.Add(ts);
      f.Shown += (o, e) => {
        cb.OnLargeBoardStarted(boards);
        cb.OnProcessStarted(new List<MiddleBoard> { rasmlar[0].Board.MiddleBoardList[1], rasmlar[1].Board.MiddleBoardList[1] });
        int n = 0; var t = new Timer { Interval = 2000 };
        t.Tick += (o2, e2) => {
          n++;
          jami.Text = (1850.0 + n).ToString(System.Globalization.CultureInfo.InvariantCulture);
          var r0 = rasmlar[0]; var mbs = r0.Board.MiddleBoardList; var mbA = mbs[1];
          if (n == 1) { eni.Text = mbA.width.ToString(); Y("ekran = polosa A eni " + mbA.width); }
          if (n == 2) {
            int k = -1; for (int z = 0; z < mbs.Count; z++) if (mbs[z] != mbA && mbs[z].layer > 1 && (k < 0 || mbs[z].width < mbs[k].width)) k = z;
            Y("keyingi polosa indeksi " + k + (k >= 0 ? " en " + mbs[k].width : ""));
            r0.opb.Boards = new List<BoardInfo> { r0.Board }; r0.opb.Next.MachiningMidBoardList[0].waitBoard.midBoardIdWait = k;
            cb.OnMiddleBoardFinished(new List<MiddleBoard> { mbA });
          }
          if (n == 3) { var k = r0.opb.Next.MachiningMidBoardList[0].waitBoard.midBoardIdWait; eni.Text = mbs[k].width.ToString(); Y("ekran = keyingi polosa " + eni.Text); }
          if (n == 4) eni.Text = "600";
          if (n == 3) cb.OnStatusChanged(MachineStatus.Processing);
          if (n == 9) cb.OnStatusChanged(MachineStatus.Ready);
          var bmp = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size)); bmp.Save("stend_" + n + ".png"); Y("rasm " + n);
          if (n == 1) t.Interval = 1000; if (n >= 22) { t.Stop(); f.Close(); }
        };
        t.Start();
      };
      Application.Run(f);
    } catch (Exception x) { Y("XATO: " + x); }
  }
}
