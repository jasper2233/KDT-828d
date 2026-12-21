// QATLAM stendi (2026-12-17): haqiqiy KDT 3.0.2.2 dagidek YOPIQ maydon nomlari chalkashtirilgan — PanelSaw.PanelCut.dll nusxasida
// (graphic, panelDraw, opb, PanelColor, hodisa maydoni) va shu stend rasmida (chizuvchi va opb maydonlari). Plagin xaritaga
// tur bo'yicha ulanishi, ranglar va o'q chiqishi tekshiriladi. KDT asosiy dasturi ishga tushirilmaydi.
using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.IO;
using System.Linq; using System.Reflection; using System.Windows.Forms; using PanelSaw.Base; using PanelSaw.PanelCut;

// KDT ning OpMidBoardBase tuzilmasini taqlid (faqat nomlar: NextMachiMiddleBoard.MachiningMidBoardList[0].waitBoard)
class SMachPanel { public int panelIdInWork; }
class SWait { public int midBoardIdWait; public SMachPanel machPanel = new SMachPanel(); }
class SMach { public SWait waitBoard = new SWait(); }
class SCur { public List<SMach> MachiningMidBoardList = new List<SMach> { new SMach() }; }
class SOpb { public List<BoardInfo> Boards; public SCur Next = new SCur();
  public SCur NextMachiMiddleBoard { get { return Next; } }
  public bool IsGetNextItemAheadOfTime { get { return true; } }
  public List<BoardInfo> GetCurrentMachiningBoardList() { return Boards; }
  public BoardInfo GetMachiningCompBoard(SMach m) { return Boards == null || Boards.Count == 0 ? null : Boards[0]; } }
// stanokdagi xarita (MulSingleTurnBoardImage) opb si = OpBoardStruct: o'ram, ichida HIMOYALANGAN (nomi chalkashtirilgan) OpMidBoardCutEx
class SStruct { protected SOpb zQ4r = new SOpb(); public SOpb Ichki { get { return zQ4r; } } public Hashtable Kesish;
  public List<BoardInfo> GetCurrentMachiningBoardList() { return zQ4r.Boards; }
  public Hashtable GetCurrentCutIdHashtableMultiple(int panelno) { return Kesish ?? new Hashtable(); } }   // KDT OpBoardStruct (ochiq)
class SinovRasm : IOpBoardImage {
  SStruct kP8xQ = new SStruct();                 // chalkashtirilgan nom (asli opb) — OpBoardStruct kabi o'ram
  OpBoardDraw hQ3wZ;                             // chalkashtirilgan nom (asli panelDraw)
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
      // "f1|f2" — ketma-ket ikki ish (stanok 17.12): plagin f1 bilan boshlagan (OnLargeBoardStarted f1), xaritada f2 (import qilingan, kesish boshlanmagan)
      string[] fayllar = (a.Length > 0 ? a[0] : "1343 Sarvar test.xml").Split('|');
      Func<string, List<BoardInfo>> oqi = fn => {
        object[] ar0 = { new List<BoardInfo>(), 0, Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Path.Combine(baza, "ish", fn), true };
        m.Invoke(Activator.CreateInstance(rdT, cl), ar0); return (List<BoardInfo>)ar0[0]; };
      object[] ar = { null, 0, null, null, null, null, null, null, Path.Combine(baza, "ish", fayllar[fayllar.Length - 1]) };
      var boards = oqi(fayllar[fayllar.Length - 1]);
      var ilk = fayllar.Length > 1 ? oqi(fayllar[0]) : boards;
      if (fayllar.Length > 1) Y("KETMA-KET: plagin " + fayllar[0] + " bilan boshlaydi (" + ilk.Count + " list), xaritada " + fayllar[1] + " (" + boards.Count + " list), kesish boshlanmagan");
      Y("ReadXml(10) -> " + boards.Count + " list, boardNum=" + ar[1]);
      if (boards.Count == 0) {
        var m2 = rdT.GetMethods().First(x => x.Name == "ReadXml" && x.GetParameters().Length == 13);
        var doc = new System.Xml.XmlDocument(); doc.Load((string)ar[8]);
        object[] ar2 = { new List<BoardInfo>(), 0, Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), Activator.CreateInstance(setT), new System.Data.DataTable(), new Dictionary<string, int>(), doc, ar[8], true, 0, false };
        m2.Invoke(rd, ar2); boards = (List<BoardInfo>)ar2[0]; Y("ReadXml(13) -> " + boards.Count);
      }
      if (a.Length > 3 && a[3].Contains("aralash")) {   // stanok 17.12: KDT xotirasidagi TargetBoard.id XML id ga teng emas — taqlid
        foreach (var bb in boards) foreach (var t in bb.TargetBoardList) { int v; if (int.TryParse(t.id, out v)) t.id = (v + 60).ToString(); }
        Y("TargetBoard.id lar +60 ga surildi (aralash)"); }
      Y("O'qildi: " + boards.Count + " list; 1-list fayli: " + boards[0].CompleteBoard.folderName + " | " + boards[0].CompleteBoard.fileName);
      var f = new Form { Name = "OperationForm", Text = "KDT_PreSize (stend) - KS828D", ClientSize = new Size(1420, 760), StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
      var ts = new ToolStrip { Name = "ToolStrip1" }; ts.Items.Add(new ToolStripButton("Войти")); ts.Items.Add(new ToolStripButton("Параметры настройки"));
      var rang = new PanelColorSetting();
      int[] tanlov = { a.Length > 1 ? int.Parse(a[1]) : 0, a.Length > 2 ? int.Parse(a[2]) : boards.FindIndex(b => b.TargetBoardList.Exists(t => t.isOffcuts)) };
      for (int bi = 0; bi < boards.Count; bi++) { var bb = boards[bi]; var m0 = bb.MiddleBoardList[0];
        Y("list " + bi + ": CompleteBoard " + bb.CompleteBoard.length + "x" + bb.CompleteBoard.width + ", MiddleBoard[0] " + m0.length + "x" + m0.width
          + ", texture>0 detallar: " + string.Join(" ", bb.TargetBoardList.Where(t => t.texture > 0).Take(4).Select(t => t.id + "(" + t.width + "x" + t.length + ")"))); }
      Y("Listlar: " + string.Join(",", tanlov));
      var rasmlar = new List<SinovRasm>();
      for (int k = 0; k < 2; k++) {
        var p = new Panel { Location = new Point(10 + k * 705, 40), Size = new Size(690, 700), BackColor = Color.White, Name = "pnlCutPanel" + k };
        f.Controls.Add(p);
        var r = new SinovRasm(p, rang) { Board = boards[Math.Max(0, tanlov[k])] };
        var tbs = r.Board.TargetBoardList.Where(t => !t.isOffcuts).ToList();
        bool kesishsiz = a.Length > 3 && a[3].Contains("kesishsiz");
        if (!kesishsiz) for (int i = 0; i < 3 && i < tbs.Count; i++) tbs[i].machined = true;             // birinchi uchdan biri — kesilgan
        if (a.Length > 3 && a[3].Contains("hammakesilgan")) foreach (var t in r.Board.TargetBoardList) t.machined = true;   // list to'liq kesilgan (qoldiqlar ham)
        if (!kesishsiz && tbs.Count > 3) r.Kesish[tbs[3].id] = 1;           // bittasi — kesilyapti
        r.Joriy[1] = 1;                                                                 // 2-polosa — joriy (KDT qizil uchburchagi)
        r.Opb.Boards = new List<BoardInfo> { r.Board };                                 // KDT: import bilan opb da joriy list darhol bor
        rasmlar.Add(r);
      }
      var eni = new TextBox { Name = "tbxCutWidth", Text = "1830", Location = new Point(1300, 5), Width = 60 }; f.Controls.Add(eni);
      var jami = new TextBox { Name = "tbxAllCutLenght", Text = "1850.0", Location = new Point(1220, 5), Width = 70 }; f.Controls.Add(jami);
      // KDT «Авто» sahifasidagi tugmalar konteyneri (stanok rasmi 17.12): 5 + 3 tugma, ostida bo'sh joy (bosim kartasi shu yerga)
      f.ClientSize = new Size(1910, 760);
      bool jadval = a.Length > 3 && a[3].Contains("jadval");   // stanok rasmi kabi: tugmalar FlowLayoutPanel da, bo'sh joy ota panelda, pastda boshqa panel
      var tug = new Panel { Name = "pnlAutoButtons", Location = new Point(1425, 40), Size = new Size(476, jadval ? 330 : 300), BackColor = Color.FromArgb(236, 236, 236), BorderStyle = BorderStyle.FixedSingle };
      Control tugOta = tug;
      if (jadval) {
        var flp = new FlowLayoutPanel { Name = "flpAutoButtons", Location = new Point(0, 0), Size = new Size(474, 190), BackColor = Color.FromArgb(236, 236, 236) };
        tug.Controls.Add(flp); tugOta = flp;
        var pos = new Panel { Name = "pnlPosition", Location = new Point(0, 262), Size = new Size(474, 66), BackColor = Color.FromArgb(225, 225, 225), BorderStyle = BorderStyle.FixedSingle };
        pos.Controls.Add(new Label { Text = "Положение толкателя:", Location = new Point(10, 20), AutoSize = true });
        pos.Controls.Add(new TextBox { Text = "199.98", Location = new Point(170, 17), Width = 90 });
        tug.Controls.Add(pos);
      }
      string[][] tl = { new[] { "btnAutoMode", "Авто" }, new[] { "btnAllZero", "Все в ноль" }, new[] { "btnToLoad", "В зону загрузки" }, new[] { "btnSawOn", "Пила ВКЛ" }, new[] { "btnAutoStart", "Пуск авт.режима" },
                        new[] { "btnForceEnd", "Принуд-ное завершение" }, new[] { "btnScoringSaw", "Подрезная пила" }, new[] { "btnTableBlow", "Поддув стола" } };
      Panel pz = null;
      for (int i = 0; i < tl.Length; i++) {
        var bt = new Panel { Name = tl[i][0], Location = new Point(8 + (i < 5 ? i : i - 5) * 92, 8 + (i < 5 ? 0 : 92)), Size = new Size(86, 86), Margin = new Padding(3), BackColor = i == 0 || i == 6 ? Color.IndianRed : Color.FromArgb(60, 60, 60) };
        bt.Controls.Add(new Label { Text = tl[i][1], ForeColor = Color.White, Dock = DockStyle.Bottom, Height = 30, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Arial", 8) });
        tugOta.Controls.Add(bt); if (tl[i][0] == "btnScoringSaw") pz = bt; }
      f.Controls.Add(tug);
      f.Controls.Add(ts);
      // "hodisasiz" — stanokdagi kabi: ish import qilingan, operator «Пуск» bosmagan — KDT dan HECH QANDAY kesish hodisasi kelmaydi
      bool hodisasiz = a.Length > 3 && a[3].Contains("hodisasiz");
      if (hodisasiz) Y("HODISASIZ: OnLargeBoardStarted / OnProcessStarted / OnMiddleBoardFinished / OnStatusChanged chaqirilmaydi");
      f.Shown += (o, e) => {
        if (!hodisasiz) cb.OnLargeBoardStarted(ilk);
        // KDT hodisasidagi polosa — xaritadagi listning NUSXASI (stanok: MulSingleTurnBoardImage SCopy ro'yxatini chizadi)
        Func<MiddleBoard, MiddleBoard> nusxa = x => (MiddleBoard)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(x, null);
        if (!hodisasiz) cb.OnProcessStarted(new List<MiddleBoard> { nusxa(rasmlar[0].Board.MiddleBoardList[1]), nusxa(rasmlar[1].Board.MiddleBoardList[1]) });
        int n = 0; var t = new Timer { Interval = 2000 };
        t.Tick += (o2, e2) => {
          n++;
          jami.Text = (1850.0 + n).ToString(System.Globalization.CultureInfo.InvariantCulture);
          var r0 = rasmlar[0]; var mbs = r0.Board.MiddleBoardList; var mbA = mbs[1];
          if (n == 1) { eni.Text = mbA.width.ToString(); Y("ekran = polosa A eni " + mbA.width); }
          if (n == 2) {
            int k = -1; for (int z = 0; z < mbs.Count; z++) if (mbs[z] != mbA && mbs[z].layer > 1 && (k < 0 || mbs[z].width < mbs[k].width)) k = z;
            Y("keyingi polosa indeksi " + k + (k >= 0 ? " en " + mbs[k].width : ""));
            r0.Opb.Boards = new List<BoardInfo> { r0.Board }; r0.Opb.Next.MachiningMidBoardList[0].waitBoard.midBoardIdWait = k;
            if (!hodisasiz) cb.OnMiddleBoardFinished(new List<MiddleBoard> { mbA });
          }
          if (n == 3) { var k = r0.Opb.Next.MachiningMidBoardList[0].waitBoard.midBoardIdWait; eni.Text = mbs[k].width.ToString(); Y("ekran = keyingi polosa " + eni.Text); }
          if (n == 4) eni.Text = "600";
          if (n == 3 && !hodisasiz) cb.OnStatusChanged(MachineStatus.Processing);
          if (n == 9 && !hodisasiz) cb.OnStatusChanged(MachineStatus.Ready);
          if (n == 6 && a.Length > 3 && a[3].Contains("listtugadi")) { Y("OnLargeBoardFinished: o'ng panel listi"); cb.OnLargeBoardFinished(new List<BoardInfo> { rasmlar[1].Board }); }
          var bmp = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size)); bmp.Save("stend_" + n + ".png"); Y("rasm " + n);
          if (n == 1) t.Interval = 1000; if (n >= 22) { t.Stop(); f.Close(); }
        };
        t.Start();
      };
      Application.Run(f);
    } catch (Exception x) { Y("XATO: " + x); }
  }
}
