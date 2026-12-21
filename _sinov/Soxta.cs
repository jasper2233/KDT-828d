using System; using System.Drawing; using System.IO; using System.Windows.Forms;
class KTugma : UserControl {
  public KTugma(string nom, string matn, int x, int y, int w, int h) {
    Name = nom; AccessibleName = matn; Left = x; Top = y; Width = w; Height = h; BackColor = Color.DimGray;
    var l = new Label { Text = matn, Dock = DockStyle.Bottom, Height = h/3, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter };
    var pb = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.Gray };
    Controls.Add(pb); Controls.Add(l);
    EventHandler k = (s, e) => OnClick(e);
    l.Click += k; pb.Click += k;
  }
}
class F : Form {
  static void Log(string s){ File.AppendAllText("bosishlar.txt", DateTime.Now.ToString("HH:mm:ss.fff")+" "+s+"\r\n"); }
  TabControl tc;
  F() {
    Text = "KDT_PreSize (Ver: 3.0.2.2,Rel.Time: 2026-07-06) - SOXTA"; FormBorderStyle = FormBorderStyle.None;
    StartPosition = FormStartPosition.Manual; Bounds = Screen.PrimaryScreen.WorkingArea; BackColor = Color.FromArgb(60,60,60);
    var men = new Panel { Name = "pnlPageSelect", Left = 0, Top = 25, Width = 1920, Height = 81, BackColor = Color.FromArgb(60,60,60) };
    Controls.Add(men);
    tc = new TabControl { Name = "TabControlMain", Left = 0, Top = 27, Width = 1920, Height = 1013 };
    string[] sah = { "Авто", "Данные", "Ручной" };
    for (int i = 0; i < sah.Length; i++) {
      int k = i; var b = new KTugma("btnPage" + (i+1), sah[i], 53 + i*98, 4, 78, 74);
      b.Click += (s,e) => { tc.SelectedIndex = k; Log("btnPage"+(k+1)); }; men.Controls.Add(b);
      var p = new TabPage(sah[i]) { BackColor = Color.Gainsboro }; tc.TabPages.Add(p);
    }
    Controls.Add(tc); men.BringToFront();
    var avto = tc.TabPages[0];
    var start = new KTugma("btnAutoStart", "Пуск авт.режима", 1817-2, 120-50, 89, 87);
    start.Click += (s,e) => { start.AccessibleName = start.AccessibleName.StartsWith("Пуск") ? "Пауза авт.режима" : "Пуск авт.режима"; start.BackColor = start.AccessibleName.StartsWith("Пауза") ? Color.IndianRed : Color.DimGray; Log("btnAutoStart -> " + start.AccessibleName); };
    avto.Controls.Add(start);
    var ochiq = new KTugma("btnOchiq", "Отключено", 1722-2, 120-50, 89, 87); ochiq.Enabled = false; ochiq.Click += (s,e) => Log("XATO: disabled bosildi!"); avto.Controls.Add(ochiq);
    var dlg = new KTugma("btnWorkList", "Список", 1627-2, 120-50, 89, 87);
    dlg.Click += (s,e) => { Log("btnWorkList"); var d = new Form { Text = "Список карт", Width = 400, Height = 300, StartPosition = FormStartPosition.CenterScreen }; var ok = new Button{Text="Закрыть", Dock=DockStyle.Bottom}; ok.Click+=(a,b2)=>d.Close(); d.Controls.Add(ok); d.ShowDialog(this); };
    avto.Controls.Add(dlg);
    var cut = new Panel { Name = "pnlCutPanel", Left = 735-2, Top = 117-50, Width = 686, Height = 634, BackColor = Color.White };
    cut.Paint += (s,e) => { e.Graphics.FillRectangle(Brushes.LightSkyBlue, 150, 20, 390, 590); e.Graphics.DrawRectangle(new Pen(Color.Red, 2), 150, 20, 390, 590); e.Graphics.DrawString("1830", Font, Brushes.Red, 330, 5); };
    avto.Controls.Add(cut);
    var sel = new Panel { Name = "UserControlPanelSimpleSelect", AccessibleName = "Текущая карта обработки: LDSP astana tekistura  2750x1830x16  <1>", Left = 733-2, Top = 763-50, Width = 688, Height = 78, BackColor = Color.WhiteSmoke };
    sel.Controls.Add(new Label { Name = "Label4", Text = "LDSP astana tekistura", Left = 160, Top = 28, Width = 230 });
    avto.Controls.Add(sel);
    var tb = new TextBox { Name = "tbxCutWidth", Text = "150", Left = 1554-2, Top = 604-50, Width = 74 }; avto.Controls.Add(tb);
    tb.TextChanged += (s,e) => Log("tbxCutWidth = " + tb.Text);
    var tb2 = new TextBox { Name = "tbxPSPosition1", Text = "200", Left = 1554-2, Top = 424-50, Width = 74 }; avto.Controls.Add(tb2);
    var data = new KTugma("btnOpenFile", "Быстрый импорт", 100, 100, 120, 90); data.Click += (s,e)=>Log("btnOpenFile"); tc.TabPages[1].Controls.Add(data);
  }
  [STAThread] static void Main() { Application.EnableVisualStyles(); Application.Run(new F()); }
}
