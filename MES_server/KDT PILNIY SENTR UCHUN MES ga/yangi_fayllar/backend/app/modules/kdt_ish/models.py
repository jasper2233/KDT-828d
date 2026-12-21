"""KDT pilniy sentr plagini jurnali va MES siz qilingan ish (egasining qarori 2026-12-17).

Qoidalar (egasi):
- Stanok MES siz ham ishlaydi — KDT hech qachon to'silmaydi. MES arrachi plaginga kirganda yoqiladi va KDT
  yopilguncha ishlaydi.
- Plagin stanokdagi HAR ishni (list, detal, daqiqalik arra statistikasi, soniyalik holat — OYY) o'z jurnaliga
  yozadi (stanokda 1 oy saqlanadi). Arrachi kirgach jurnal shu yerga keladi (`POST /bridge-agents/kdt-ish`).
- MES ga kirilmasdan qilingan ish uchun haq to'lanmaydi va u KEYIN KIRGAN arrachining hisobiga yoziladi:
  MES belgilagan stavka (m², detal, list) bo'yicha baholanadi, kassaga to'lanmasa — ish haqidan ushlanadi.
- MES ga kirib turib MES ga tegishli bo'lmagan (begona) fayl kesilsa ham — xuddi shunday.
- MES buyurtmasining MES siz kesilgan detallari MES da «kesildi» deb belgilanadi (haqsiz skan).
"""

from datetime import date, datetime
from decimal import Decimal
from typing import Any

from sqlalchemy import BigInteger, CheckConstraint, Date, DateTime, ForeignKey, Index, Numeric, String, text
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column

from app.models.base import BaseModel

#: MES siz ish turlari: `kirmasdan` — arrachi MES ga kirmagan paytdagi HAR ish; `begona` — arrachi kirgan,
#: lekin MES ga tegishli bo'lmagan fayl (fleshka, Telegram ...) kesilgan
MESSIZ_TURLARI = ("kirmasdan", "begona")
#: Stavka birliklari. `mes_*` — MES buyurtmasining (MES siz kesilgan) detallari/listlari: ular MES da baribir
#: «kesildi» bo'ladi va egasining qarori bilan (2026-12-17) USHLANMAYDI — stavka yo'q bo'lsa 0. Moliya ularga
#: narx faqat chora (shtraf) sifatida qo'yadi: hammaga yoki qayta-qayta buzgan arrachiga alohida
MESSIZ_BIRLIKLAR = ("m2", "detal", "list", "mes_m2", "mes_detal", "mes_list")
#: Stavkasi yozilmagan bo'lsa 0 deb olinadigan birliklar (qolganlariga stavka shart — jim nol bo'lmasin)
MESSIZ_NOL_BIRLIKLAR = ("mes_m2", "mes_detal", "mes_list")
#: Chek QR'i: MES nusxasi bo'lmagan detalga plagin o'zi chiqargan chek (`MXKDT:` + jurnal yozuvi id si)
CHEK_PREFIKS = "MXKDT:"


class KdtIshYozuv(BaseModel):
    """Plagin jurnalining bitta yozuvi — o'zgarmagan holda (`malumot`), zanjir tekshiruvi natijasi bilan.

    Zanjir (plagin `Hisob.cs`): `xesh = sha256(oldingi + "|" + m)[:32]`, `m` — yozuvning JSON matni (aynan
    plagin yozgani), `m` ichida `oldingi` — oldingi yozuvning xeshi. Plagin fayli o'chirilsa/tahrirlansa
    keyingi yozuv `zanjir_ok=false` bo'ladi va `KdtZanjir.uzilishlar` oshadi (admin ko'radi)."""

    __tablename__ = "kdt_ish_yozuv"
    __table_args__ = (
        Index("ux_kdt_ish_yozuv", "machine_id", "yozuv_id", unique=True),
        Index("ix_kdt_ish_yozuv_seq", "machine_id", "seq"),
        Index("ix_kdt_ish_yozuv_vaqt", "machine_id", "vaqt"),
        #: MES siz kesilgan MES buyurtmasi detallari — «kesildi» belgisi kutilmoqda (`service.belgila`)
        Index(
            "ix_kdt_ish_yozuv_belgilash",
            "machine_id",
            "seq",
            postgresql_where=text("tur = 'detal' AND NOT mes AND natija IS NULL"),
        ),
        #: Chek bo'yicha qidiruv (yorliqdagi QR skanlansa) — «tizimdan qayta chiqarib yopishtirish» (egasi)
        Index("ix_kdt_ish_yozuv_chek", "chek", postgresql_where=text("chek IS NOT NULL")),
    )

    machine_id: Mapped[int] = mapped_column(ForeignKey("machine.id"), kw_only=True)
    agent_id: Mapped[int | None] = mapped_column(ForeignKey("bridge_agent.id"), default=None, kw_only=True)
    #: Plagin bergan id (uuid hex) — takror yuborish shu bo'yicha tashlanadi
    yozuv_id: Mapped[str] = mapped_column(String(32), kw_only=True)
    seq: Mapped[int] = mapped_column(BigInteger, kw_only=True)
    #: Stanokda yozilgan vaqt (plagin soati; kelajakka ketgan bo'lsa — server vaqti)
    vaqt: Mapped[datetime] = mapped_column(DateTime(timezone=True), kw_only=True)
    #: list | list_tugadi | detal | stat | holat | mes_kirish | mes_chiqish | plaginsiz_kesim
    tur: Mapped[str] = mapped_column(String(20), kw_only=True)
    #: Yozilgan paytda arrachi MES ga kirgan edimi
    mes: Mapped[bool] = mapped_column(kw_only=True)
    #: Plagin aytgan arrachi (FK EMAS: plagin xato id yuborsa butun partiya yiqilmasin — tekshiruv `service` da)
    arrachi_id: Mapped[int | None] = mapped_column(default=None, kw_only=True)
    xesh: Mapped[str] = mapped_column(String(32), kw_only=True)
    oldingi: Mapped[str] = mapped_column(String(32), kw_only=True)
    zanjir_ok: Mapped[bool] = mapped_column(kw_only=True)
    malumot: Mapped[dict[str, Any]] = mapped_column(JSONB, default_factory=dict, kw_only=True)
    #: Qayta ishlash natijasi (masalan «belgilandi: QR…», «rad: E004 …») — diagnostika
    natija: Mapped[str | None] = mapped_column(String(300), default=None, kw_only=True)
    #: `detal`: stanokda chiqqan chekning QR'i — MES nusxasi QR'i yoki `MXKDT:<yozuv_id>` (plagin o'z chegi).
    #: Egasi (2026-12-17): har kesilgan detalga chek chiqadi va uning id si tizimda turadi
    chek: Mapped[str | None] = mapped_column(String(120), default=None, kw_only=True)


class KdtZanjir(BaseModel):
    """Stanok bo'yicha jurnal zanjirining oxirgi nuqtasi va uzilishlar hisobi."""

    __tablename__ = "kdt_zanjir"

    machine_id: Mapped[int] = mapped_column(ForeignKey("machine.id"), unique=True, kw_only=True)
    oxirgi_seq: Mapped[int] = mapped_column(BigInteger, default=0, kw_only=True)
    oxirgi_xesh: Mapped[str] = mapped_column(String(32), default="", kw_only=True)
    uzilishlar: Mapped[int] = mapped_column(default=0, kw_only=True)
    oxirgi_uzilish_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), default=None, kw_only=True)
    oxirgi_uzilish: Mapped[str | None] = mapped_column(String(300), default=None, kw_only=True)
    oxirgi_qabul_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), default=None, kw_only=True)


class MessizIsh(BaseModel):
    """MES siz qilingan ish — bitta «hisob» (baholanadi, kassaga to'lanadi yoki ish haqidan ushlanadi).

    `kirmasdan`: stanokda arrachi kirmagan davr. Shu davr OCHIQ qator bo'lib yig'iladi (`employee_id` NULL), keyingi
    `mes_kirish` uni yopadi va kirgan arrachiga yozadi (`kun` — kirgan kun). KDT kirilmasdan yopilib, hech kim
    kirmasa — qator egasiz qoladi, direktor egasini belgilaydi yoki kechiradi.
    `begona`: kirgan arrachi MES ga tegishli bo'lmagan faylni kesdi — arrachi × kun bo'yicha bitta qator.

    Summa — MES stavkasi (`MessizStavka`) bo'yicha, qator har o'zgarganda qayta hisoblanadi; vedomost tasdiqlanganda
    yoki kechirilganda qotadi (`qotirilgan_at`) — keyin kelgan yozuv yangi qatorga tushadi.
    To'langan summa saqlanmaydi: kassa jurnalidan hisoblanadi (`MessizTolov` + storno)."""

    __tablename__ = "messiz_ish"
    __table_args__ = (
        CheckConstraint("turi IN ('kirmasdan', 'begona')", name="ck_messiz_ish_turi"),
        Index(
            "ix_messiz_ish_ochiq",
            "machine_id",
            "turi",
            postgresql_where=text("qotirilgan_at IS NULL AND NOT is_deleted"),
        ),
        Index("ix_messiz_ish_hodim", "employee_id", "kun"),
    )

    machine_id: Mapped[int] = mapped_column(ForeignKey("machine.id"), kw_only=True)
    turi: Mapped[str] = mapped_column(String(10), kw_only=True)
    employee_id: Mapped[int | None] = mapped_column(ForeignKey("employee.id"), default=None, kw_only=True)
    #: Hisob kuni (Toshkent): `kirmasdan` — arrachi kirgan kun, `begona` — ish kuni. Vedomost davri shu bo'yicha
    kun: Mapped[date] = mapped_column(Date, kw_only=True)
    dan: Mapped[datetime] = mapped_column(DateTime(timezone=True), kw_only=True)
    gacha: Mapped[datetime] = mapped_column(DateTime(timezone=True), kw_only=True)
    #: MES ga tegishli bo'lmagan (begona) fayllardan
    list_soni: Mapped[int] = mapped_column(default=0, kw_only=True)
    detal_soni: Mapped[int] = mapped_column(default=0, kw_only=True)
    m2: Mapped[Decimal] = mapped_column(Numeric(12, 3), default=Decimal(0), kw_only=True)
    #: MES buyurtmasi fayllaridan (faqat `kirmasdan`)
    mes_list_soni: Mapped[int] = mapped_column(default=0, kw_only=True)
    mes_detal_soni: Mapped[int] = mapped_column(default=0, kw_only=True)
    mes_m2: Mapped[Decimal] = mapped_column(Numeric(12, 3), default=Decimal(0), kw_only=True)
    #: Kesilgan fayllar nomi (ko'pi bilan 50 ta) — direktor va arrachi nima kesilganini ko'rsin
    fayllar: Mapped[list[str]] = mapped_column(JSONB, default_factory=list, kw_only=True)
    summa: Mapped[Decimal] = mapped_column(Numeric(16, 2), default=Decimal(0), kw_only=True)
    #: Hajmi bor birliklardan birortasiga stavka yo'q — vedomost yaratilmaydi (jim nol bo'lmasin)
    stavkasiz: Mapped[bool] = mapped_column(default=False, kw_only=True)
    #: `kirmasdan`: davr yopilgan (arrachi kirgan) payt va o'sha `mes_kirish` yozuvi
    yopilgan_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), default=None, kw_only=True)
    kirish_yozuv_id: Mapped[str | None] = mapped_column(String(32), default=None, kw_only=True)
    #: Tasdiqlangan vedomostga kirgan yoki kechirilgan — endi o'zgarmaydi
    qotirilgan_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), default=None, kw_only=True)
    kechirildi_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), default=None, kw_only=True)
    kechirgan_id: Mapped[int | None] = mapped_column(ForeignKey("user.id"), default=None, kw_only=True)
    kechirish_izoh: Mapped[str | None] = mapped_column(String(300), default=None, kw_only=True)


class MessizStavka(BaseModel):
    """MES siz ish narxi (so'm / birlik) — moliya belgilaydi, `amal_boshi` dan (tarix, `IshStavka` kabi).

    `employee_id` bo'lsa — faqat shu arrachiga (qayta-qayta MES ga kirmay ishlagan arrachiga chora/shtraf, egasi
    2026-12-17); bo'lmasa — hammaga. Arrachining o'z stavkasi bo'lsa u umumiydan ustun."""

    __tablename__ = "messiz_stavka"
    __table_args__ = (
        CheckConstraint("narx >= 0", name="ck_messiz_stavka_narx"),
        CheckConstraint("turi IN ('kirmasdan', 'begona')", name="ck_messiz_stavka_turi"),
        CheckConstraint(
            "birlik IN ('m2', 'detal', 'list', 'mes_m2', 'mes_detal', 'mes_list')", name="ck_messiz_stavka_birlik"
        ),
        Index(
            "ix_messiz_stavka_kalit",
            "turi",
            "birlik",
            "amal_boshi",
            unique=True,
            postgresql_where=text("employee_id IS NULL AND NOT is_deleted"),
        ),
        Index(
            "ix_messiz_stavka_hodim",
            "turi",
            "birlik",
            "employee_id",
            "amal_boshi",
            unique=True,
            postgresql_where=text("employee_id IS NOT NULL AND NOT is_deleted"),
        ),
    )

    turi: Mapped[str] = mapped_column(String(10), kw_only=True)
    birlik: Mapped[str] = mapped_column(String(10), kw_only=True)
    narx: Mapped[Decimal] = mapped_column(Numeric(14, 2), kw_only=True)
    amal_boshi: Mapped[date] = mapped_column(Date, kw_only=True)
    employee_id: Mapped[int | None] = mapped_column(ForeignKey("employee.id"), default=None, kw_only=True)
    yozgan_id: Mapped[int | None] = mapped_column(ForeignKey("user.id"), default=None, kw_only=True)


class MessizTolov(BaseModel):
    """Kassa kirim orderi (`maqsad='messiz'`) qaysi MES siz ish uchun. Order bilan BIR tranzaksiyada yoziladi;
    storno orderi bu yerga yozilmaydi — u `kassa_order.storno_of_id` orqali topiladi."""

    __tablename__ = "messiz_tolov"

    kassa_order_id: Mapped[int] = mapped_column(ForeignKey("kassa_order.id"), unique=True, kw_only=True)
    messiz_ish_id: Mapped[int] = mapped_column(ForeignKey("messiz_ish.id"), index=True, kw_only=True)


class KdtHaqsizSkan(BaseModel):
    """MES siz kesilgan MES buyurtmasi detali uchun yozilgan skan: progress uchun (detal ARRA dan o'tdi), ish haqiga
    KIRMAYDI (`tannarx.skan_haqlari` bu jadvaldagi skanlarni tashlaydi)."""

    __tablename__ = "kdt_haqsiz_skan"

    scan_id: Mapped[int] = mapped_column(ForeignKey("scan.id"), unique=True, kw_only=True)
    machine_id: Mapped[int] = mapped_column(ForeignKey("machine.id"), kw_only=True)
    #: Jurnal yozuvi (`KdtIshYozuv.yozuv_id`) — detal stanokda aslida qachon kesilgani shu yerda
    yozuv_id: Mapped[str] = mapped_column(String(32), kw_only=True)
    kesilgan_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), kw_only=True)
