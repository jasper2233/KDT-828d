"""Stanok cheki — MES cheki maketida (`services/labels.render_label_png`), 80×60 mm, 203 dpi (egasi, 2026-12-17).

Egasi: «MES tizimidagi ish kesilsa ham, tizimsiz kesilsa ham chek chiqsin va har birining id si tizimga yozilsin —
muammo bo'lsa detallar bo'yicha tizimdan qaytadan chiqarib, cheklarini yopishtirib berishimiz kerak». «Bizga o'zimizni
chek kerak — MES cheki (MX kroyda qanday chiqsa). MES yoqilmasdan ishlansa ham stanokdan MES tizimimiz qabul qiladigan
chek chiqishi kerak.»

Stanokda MES detali MES siz kesilsa plagin MES ning O'ZI chizgan chekini chiqaradi (`bridge_kdt_cheklar_oldindan` —
sanasiz PNG oldindan yuklanadi). Bu modul — qolgan holat (begona fayl yoki MES nusxasi topilmagan): o'sha maket,
QR esa plagin yozgan `chek` (`MXKDT:<yozuv_id>` yoki MES nusxasi). Plagindagi `Chek.cs` `Chiz` bilan bir xil joylashuv:
logo, N<label>, ID, loyiha, o'lcham, detal nomi, holat qatori («MES SIZ · stanok · № seq»), material, sana; o'ngda QR
(40;1 mm, 16 mm) va eskiz. MES «Cheklar» sahifasidan qayta chiqarish uchun stanok printer agentiga PNG bo'lib boradi.
"""

from dataclasses import dataclass
from datetime import datetime
from typing import Any

from PIL import Image, ImageDraw

from app.services.labels import SANA_JOYI, _canvas, _font, _n, _paste_logo, _to_1bit_png


@dataclass
class ChekData:
    #: QR matni: MES nusxasi QR'i yoki `MXKDT:<yozuv_id>`
    qr: str
    #: Jurnal raqami (stanokda o'suvchi) — MES da qidirish uchun «№ 12345»
    seq: int
    vaqt: datetime
    stanok: str
    uzunlik: float
    eni: float
    material: str
    qalinlik: float
    fayl: str
    buyurtma: str
    label: int
    #: `True` — detal MES buyurtmasiniki (lekin MES siz kesilgan)
    mesniki: bool
    #: MES ga kirmasdan kesilgan
    mes_siz: bool
    arrachi: str = ""
    #: MES dan (buyurtma + label bo'yicha topilsa): detal va loyiha nomi, nusxa raqami/soni, tekstura
    nom: str = ""
    loyiha: str = ""
    nusxa_no: int = 0
    soni: int = 0
    tekstura: bool = False


def render_chek_png(d: ChekData) -> bytes:  # noqa: C901 — chiziqli layout kodi (labels.render_label_png kabi)
    """MES cheki maketi: chap ustun matnlar, o'ngda QR (tepada) va eskiz (uzun tomon vertikal)."""
    import qrcode

    img, draw, mm = _canvas()

    def text(
        x: float, y: float, t: str, size_mm: float, bold: bool = False, anchor: str = "la", max_mm: float | None = None
    ) -> None:
        font = _font(size_mm, bold)
        if max_mm is not None:
            while t and draw.textlength(t, font=font) > max_mm * mm:
                t = t[:-1]
        if t:
            draw.text((x * mm, y * mm), t, fill="black", font=font, anchor=anchor)

    if not _paste_logo(img, width_mm=22, xy=(3 * mm, 1 * mm)):
        text(5, 1, "MEBELIX", 4, bold=True)

    if d.label:
        text(26, 1.2, f"N{d.label}", 5.0, bold=True)
        if d.nusxa_no and d.soni > 1:
            text(26, 6.4, f"{d.nusxa_no}/{d.soni}", 3.0, bold=True)
    elif d.nusxa_no and d.soni > 1:
        text(26, 2.5, f"{d.nusxa_no}/{d.soni}", 4.0, bold=True)

    # ID = QR matni — labels.py dagi qoida: sig'guncha kichrayadi, baribir sig'masa BOSHIDAN qisqaradi
    id_text = d.qr
    id_size = next(
        (s for s in (2.7, 2.4, 2.2, 2.0, 1.8, 1.6) if draw.textlength(id_text, font=_font(s)) <= 34 * mm), 1.6
    )
    while len(id_text) > 1 and draw.textlength(id_text, font=_font(id_size)) > 34 * mm:
        id_text = id_text[1:]
    text(5, 9.5, id_text, id_size)

    fayl_nomi = d.fayl.rsplit(".", 1)[0] if d.fayl.lower().endswith(".xml") else d.fayl
    text(5, 13.5, d.loyiha or d.buyurtma or fayl_nomi, 3.3, bold=True, max_mm=34)
    if d.uzunlik and d.eni:
        text(28, 24, f"{_n(d.uzunlik)} x {_n(d.eni)}", 4.6, bold=True, anchor="ma")
    text(5, 36.5, d.nom or fayl_nomi, 3.3, bold=True, max_mm=44)
    if d.arrachi:
        text(5, 41.5, f"Arrachi: {d.arrachi}", 2.9, max_mm=47)
    belgi = "MES SIZ" if d.mes_siz else "BEGONA FAYL" if not d.mesniki else "STANOK"
    text(5, 45.3, f"{belgi} · {d.stanok}" + (f" · № {d.seq}" if d.seq else ""), 2.9, max_mm=47)
    mat = d.material.strip()
    if d.qalinlik and _n(d.qalinlik) not in mat:
        mat = f"{mat} {_n(d.qalinlik)}".strip()
    text(5, 49, mat, 2.9, bold=True, max_mm=36 if d.tekstura else 50)
    if d.tekstura:
        text(42, 49, "TEKSTURA", 2.6, bold=True)
    sx, sy, smm = SANA_JOYI
    text(sx, sy, d.vaqt.strftime("%Y.%m.%d %H:%M"), smm, anchor="ra")

    # QR — 16 mm, (40;1) mm; NEAREST, butun piksel modul (skanerga keskin)
    qr = qrcode.QRCode(border=0, box_size=1, error_correction=qrcode.constants.ERROR_CORRECT_M)
    qr.add_data(d.qr)
    qr.make(fit=True)
    q_img = qr.make_image(fill_color="black", back_color="white").convert("RGB")
    qr_px = 16 * mm
    modul = max(1, qr_px // int(q_img.size[0]))
    q_img = q_img.resize((int(q_img.size[0]) * modul, int(q_img.size[1]) * modul), Image.Resampling.NEAREST)
    img.paste(q_img, (40 * mm + (qr_px - int(q_img.size[0])) // 2, 1 * mm + (qr_px - int(q_img.size[1])) // 2))

    # Eskiz: uzun tomon vertikal; en pastda, uzunlik o'ngda aylantirilgan (labels.py bilan bir xil o'lchamlar)
    if d.uzunlik and d.eni:
        uzun, qisqa = max(d.uzunlik, d.eni), min(d.uzunlik, d.eni)
        off, bt = int(1 * mm), max(2, int(0.6 * mm))
        area_x, area_y, area_w, area_h = int(58.5 * mm), 3 * mm, 15 * mm, 46 * mm
        bh = area_h
        bw = max(5 * mm, int(bh * qisqa / uzun))
        if bw > area_w:
            bw = area_w
            bh = min(area_h, int(bw * uzun / qisqa))
        bx, by = area_x + (area_w - bw) // 2, area_y
        draw.rectangle((bx, by, bx + bw, by + bh), outline="black", width=2)
        draw.text(
            (bx + bw // 2, by + bh + off + bt + int(0.6 * mm)),
            _n(qisqa),
            fill="black",
            font=_font(3.2, bold=True),
            anchor="ma",
        )
        vt, vfont = _n(uzun), _font(3.2, bold=True)
        vbb = draw.textbbox((0, 0), vt, font=vfont)
        vimg: Any = Image.new("RGB", (int(vbb[2]) + 2, int(vbb[3]) + 2), "white")
        vdraw = ImageDraw.Draw(vimg)
        vdraw.fontmode = "1"
        vdraw.text((1, 1), vt, fill="black", font=vfont)
        vimg = vimg.rotate(90, expand=True)
        vx = min(bx + bw + off + bt + int(0.6 * mm), int(img.width) - int(vimg.width) - 1)
        img.paste(vimg, (vx, by + (bh - int(vimg.height)) // 2))

    return _to_1bit_png(img)


__all__ = ["ChekData", "render_chek_png"]
