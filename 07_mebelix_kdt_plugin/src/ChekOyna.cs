// MebeliX qo'shimcha — stanokda chiqqan cheklarni qayta chiqarish (MES siz / begona fayl detallari, Chek.cs).
// Ma'lumot stanokdagi ish jurnalidan (31 kun) — MES ga kirish ham, internet ham shart emas. Qidirish: № (chekdagi raqam),
// QR, o'lcham, fayl, buyurtma. MES dagi nusxasi ham bor: MES → «KDT cheklari» (/kdt-cheklar).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    class ChekOyna : Form
    {
        public ChekOyna(Plagin p)
        {
            Text = "MebeliX — stanokdagi cheklar"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(1000, 640); Font = new Font("Segoe UI", 12);
            Controls.Add(new Label { Text = "Oxirgi " + Hisob.SaqlashKun + " kunda stanokda chiqqan cheklar (MES siz yoki begona fayl detallari)", AutoSize = true, Location = new Point(16, 12) });
            var qidir = new TextBox { Location = new Point(16, 42), Width = 400, Font = new Font("Segoe UI", 14) };
            Controls.Add(new Label { Text = "Qidirish (№, QR, o'lcham, fayl, buyurtma):", AutoSize = true, Location = new Point(430, 47), ForeColor = Color.DimGray });
            Controls.Add(qidir);
            var jad = new ListView { Location = new Point(16, 82), Size = new Size(968, 460), View = View.Details, FullRowSelect = true, MultiSelect = true, Font = new Font("Segoe UI", 12), HideSelection = false };
            jad.Columns.Add("№", 80); jad.Columns.Add("Vaqt", 140); jad.Columns.Add("O'lcham", 120); jad.Columns.Add("Material", 190);
            jad.Columns.Add("Fayl", 200); jad.Columns.Add("Buyurtma", 110); jad.Columns.Add("QR", 110);
            Controls.Add(jad);
            var holat = new Label { AutoSize = false, Size = new Size(600, 70), Location = new Point(16, 556), ForeColor = Color.DimGray };
            Controls.Add(holat);
            var chiqar = new Button { Text = "Qayta chiqarish", Size = new Size(200, 50), Location = new Point(650, 570), Font = new Font("Segoe UI", 13, FontStyle.Bold) };
            var yop = new Button { Text = "Yopish", Size = new Size(110, 50), Location = new Point(874, 570) };
            Controls.Add(chiqar); Controls.Add(yop);
            yop.Click += (o, e) => Close();

            List<ChekMalumot> cheklar = new List<ChekMalumot>();
            Action toldir = () =>
            {
                jad.BeginUpdate(); jad.Items.Clear();
                string q = qidir.Text.Trim().ToLowerInvariant().TrimStart('№', ' ');
                foreach (var d in cheklar)
                {
                    string olcham = d.Uzunlik.ToString("0", CultureInfo.InvariantCulture) + "×" + d.Eni.ToString("0", CultureInfo.InvariantCulture);
                    string buy = d.Mesniki && d.Buyurtma.Length > 0 ? d.Buyurtma + " №" + d.Label : "";
                    if (q.Length > 0 && !(d.Seq + " " + d.Qr + " " + olcham + " " + d.Fayl + " " + buy + " " + d.Material).ToLowerInvariant().Contains(q)) continue;
                    if (jad.Items.Count >= 1000) break;
                    jad.Items.Add(new ListViewItem(new[] { d.Seq.ToString(), d.Vaqt.ToString("dd.MM HH:mm"), olcham, d.Material, d.Fayl, buy,
                        d.Qr.StartsWith(Chek.Prefiks) ? "stanok" : "MES" }) { Tag = d });
                }
                jad.EndUpdate();
            };
            qidir.TextChanged += (o, e) => toldir();
            Shown += (o, e) =>
            {
                Cursor = Cursors.WaitCursor; holat.Text = "Jurnal o'qilmoqda…";
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    var r = p.Hisob != null ? p.Hisob.Cheklar(Hisob.SaqlashKun) : new List<ChekMalumot>();
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            Cursor = Cursors.Default; cheklar = r;
                            holat.ForeColor = Color.DimGray;
                            holat.Text = r.Count + " ta chek." + (p.Cheklar != null && p.Cheklar.OxirgiXato.Length > 0 ? "\nPrinter: " + p.Cheklar.OxirgiXato : "");
                            toldir(); qidir.Focus();
                        }));
                    }
                    catch { }
                });
            };
            chiqar.Click += (o, e) =>
            {
                if (jad.SelectedItems.Count == 0) { holat.ForeColor = Color.Firebrick; holat.Text = "Ro'yxatdan chekni tanlang"; return; }
                if (p.Cheklar == null) return;
                int n = 0;
                foreach (ListViewItem it in jad.SelectedItems)
                {
                    var d = (ChekMalumot)it.Tag;
                    // MES nusxasi bo'lsa — MES chizgan chek (keshda turgan bo'lsa), aks holda MES maketi
                    if (string.IsNullOrEmpty(d.PngYol) && p.Nusxa != null) d.PngYol = p.Nusxa.PngYol(d.Qr);
                    p.Cheklar.Chiqar(d); n++;
                    Jurnal.Yoz("Chek qayta chiqarildi (stanok): № " + d.Seq + " " + d.Qr);
                }
                holat.ForeColor = Color.DarkGreen;
                holat.Text = n + " ta chek printerga yuborildi" + (p.Cheklar.OxirgiXato.Length > 0 ? "\nOxirgi xato: " + p.Cheklar.OxirgiXato : "");
            };
        }
    }
}
