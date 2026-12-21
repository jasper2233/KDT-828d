using System; using System.Drawing; using System.IO; using System.Windows.Forms;
class F : Form {
  Image[] r = { Image.FromFile("avto.png"), Image.FromFile("ruchnoy.png") }; int k = 0; Panel cut;
  F() {
    Text = "KDT_PreSize (Ver: 3.0.2.2,Rel.Time: 2026-07-06) - KS828D"; FormBorderStyle = FormBorderStyle.None;
    StartPosition = FormStartPosition.Manual; Bounds = new Rectangle(0,0,1920,1040); BackgroundImage = r[0]; BackgroundImageLayout = ImageLayout.None;
    var men1 = new Panel { Name="btnPage1", AccessibleName="Авто", Bounds=new Rectangle(53,29,78,74), BackColor=Color.Transparent }; men1.Click += (s,e)=>Sah(0);
    var men3 = new Panel { Name="btnPage3", AccessibleName="Ручной", Bounds=new Rectangle(249,29,78,74), BackColor=Color.Transparent }; men3.Click += (s,e)=>Sah(1);
    Controls.Add(men1); Controls.Add(men3);
    cut = new Panel { Name="pnlCutPanel", Bounds=new Rectangle(735,117,686,634), BackColor=Color.Transparent }; Controls.Add(cut);
    Controls.Add(new Panel { Name="UserControlPanelSimpleSelect", AccessibleName="Текущая карта обработки: ldsp astana tekistura  2750x1830x18  <1>", Bounds=new Rectangle(1300,770,1,1) });
    Controls.Add(new TextBox { Name="tbxCutWidth", Text="1830", Bounds=new Rectangle(1300,780,1,1) });
  }
  void Sah(int i){ k=i; BackgroundImage=r[i]; cut.Visible = i==0; Invalidate(true); }
  [STAThread] static void Main(){ Application.Run(new F()); }
}
