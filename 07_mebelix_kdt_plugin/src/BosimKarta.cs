// MebeliX qo'shimcha — prijim bosimi kartasi KDT «Авто» sahifasida, KDT tugmalari ostidagi bo'sh joyda (egasi 17.12:
// «bosim datchigi holati shu yerda edi» — avvalgi O'Z PANEL dagi karta: Давление N · nom (АВТО), sabab, Текстура · material).
// KDT ning hech narsasi o'zgartirilmaydi: karta KDT tugmalari konteyneriga XOTIRADA qo'shiladi, faqat tugmalardan PASTDAGI bo'sh
// joyga joylanadi va KDT tugmalari ORTIDA turadi (SendToBack) — KDT tugmasini hech qachon yopmaydi. Joy bo'lmasa (KDT tugmalari
// joylashuvi boshqacha) karta ko'rsatilmaydi va jurnalga konteyner tarkibi yoziladi. Kartani bosish — bosim rejimi menyusi
// (asboblar panelidagi «● Давление» bilan bir xil). Sozlama: BosimKarta=1/0.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    class BosimKarta : Panel
    {
        public string Sarlavha = "", Sabab = "", Tekstura = "";
        public Color Doira = Color.Silver;

        public BosimKarta()
        {
            Name = "mebelixBosimKarta";
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                var r = ClientRectangle;
                using (var pn = new Pen(Color.FromArgb(0xB8, 0xB8, 0xB8))) g.DrawRectangle(pn, 0, 0, r.Width - 1, r.Height - 1);
                int d = Math.Max(18, Math.Min(56, r.Height - 24));
                int x0 = 12, y0 = (r.Height - d) / 2;
                using (var br = new SolidBrush(Doira)) g.FillEllipse(br, x0, y0, d, d);
                using (var pn = new Pen(Color.FromArgb(90, 0, 0, 0), 1.5f)) g.DrawEllipse(pn, x0, y0, d, d);
                int tx = x0 + d + 14, tw = Math.Max(40, r.Width - tx - 8);
                float y = Math.Max(4, (r.Height - 70) / 2f);
                using (var f1 = new Font("Segoe UI", 14f, FontStyle.Bold))
                using (var f2 = new Font("Segoe UI", 9f))
                using (var f3 = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
                {
                    g.DrawString(Sarlavha, f1, Brushes.Black, new RectangleF(tx, y, tw, 28), sf); y += 28;
                    if (Sabab.Length > 0) { using (var br = new SolidBrush(Color.FromArgb(0x70, 0x70, 0x70))) g.DrawString(Sabab, f2, br, new RectangleF(tx, y, tw, 18), sf); }
                    y += 19;
                    if (Tekstura.Length > 0) { using (var br = new SolidBrush(Color.FromArgb(0x8B, 0x45, 0x13))) g.DrawString(Tekstura, f3, br, new RectangleF(tx, y, tw, 20), sf); }
                }
                using (var f = new Font("Segoe UI", 7.5f, FontStyle.Bold))
                using (var br = new SolidBrush(Color.FromArgb(0xC8, 0x9B, 0x1E)))
                {
                    var o = g.MeasureString("MebeliX", f);
                    g.DrawString("MebeliX", f, br, r.Width - o.Width - 4, r.Height - o.Height - 2);
                }
            }
            catch { }
        }
    }
}
