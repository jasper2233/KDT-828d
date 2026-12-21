"""KDT pilniy sentr plagini API (egasining qarori 2026-12-17).

Plagin (agent tokeni, Bearer — `bridge_agents._arra_machine`):
- `POST /bridge-agents/kdt-ish` — ish jurnali (MES siz ish ham), zanjir tekshiruvi bilan. HAR DOIM 200 (zanjir
  uzilgan bo'lsa ham): plagin 200 olmaguncha yuborishni to'xtatmaydi, uzilish esa adminga ko'rinadi.
- `GET /bridge-agents/kdt-ishlar` — shu arra uchun ishlar navbati (prioritet, mijoz nomi, KDT fayllari).
- `GET /bridge-agents/kdt-ishlar/{order_id}/fayl/{file_id}` — KDT ish faylini yuklab olish.

Moliya (direktor, moliyachi; to'lov — kassir ham): `/messiz-ish/...` — MES siz ish, stavkalar, kechirish,
egasini belgilash, kassaga to'lov, stanok jurnali zanjiri holati.
"""

import logging
from datetime import date, datetime, timedelta
from decimal import Decimal
from pathlib import Path
from typing import Annotated, Any, Literal

from fastapi import APIRouter, Depends, Header, HTTPException, Request
from fastapi.responses import FileResponse
from pydantic import BaseModel, ConfigDict, Field
from sqlalchemy import case, func, or_, select

from app.api.deps import SessionDep, client_ip, require_roles
from app.api.routes.bridge_agents import _arra_machine
from app.core.config import TASHKENT_TZ, upload_root
from app.core.ws import ws_manager
from app.crud import log_action
from app.models import (
    BridgeAgent,
    Client,
    Employee,
    Machine,
    Order,
    OrderFile,
    Part,
    PartInstance,
    PartRoute,
    Scan,
    User,
)
from app.models.enums import FileKind, OrderStatus, UserRole
from app.models.order import PRIORITY_RANK
from app.modules.kassa import services as kassa
from app.modules.kdt_ish import service as s
from app.modules.kdt_ish.models import KdtZanjir, MessizIsh, MessizStavka, MessizTolov

log = logging.getLogger(__name__)
bridge_router = APIRouter(prefix="/bridge-agents", tags=["bridge-agents"])
router = APIRouter(prefix="/messiz-ish", tags=["messiz-ish"])

MoliyaUser = Annotated[User, Depends(require_roles(UserRole.DIRECTOR, UserRole.MOLIYACHI))]
DirektorUser = Annotated[User, Depends(require_roles(UserRole.DIRECTOR))]
KassaUser = Annotated[User, Depends(require_roles(UserRole.DIRECTOR, UserRole.MOLIYACHI, UserRole.KASSIR))]

#: KDT import oynasi qabul qiladigan fayl turlari (KDT: «*.kdtsaw;*.xml;*.txt;*.saw;*.ptx;*.job;*.mcut»)
KDT_KENGAYTMALAR = (".kdtsaw", ".xml", ".txt", ".saw", ".ptx", ".job", ".mcut")


# ───────────────────────── plagin: jurnal ─────────────────────────
class KdtIshPush(BaseModel):
    #: Plagin jurnal fayli qatorlari: `{"m": "<yozuv JSON matni>", "h": "<xesh>"}`. Har biri `service._tahlil`
    #: da tekshiriladi — buzuq qator butun partiyani 422 qilib plagin navbatini to'smasin (`buzuq` da sanaladi)
    yozuvlar: Annotated[list[Any], Field(max_length=500)]


class KdtIshNatija(BaseModel):
    qabul: int
    takror: int
    buzuq: int
    zanjir: Literal["ok", "uzilgan"]
    uzilishlar: int
    oxirgi_seq: int
    belgilandi: int = 0
    xatolar: list[str] = []


@bridge_router.post("/kdt-ish", response_model=KdtIshNatija, operation_id="bridge_kdt_ish")
async def bridge_kdt_ish(db: SessionDep, body: KdtIshPush, authorization: str = Header(default="")) -> KdtIshNatija:
    """KDT plaginining ish jurnali: list, detal, daqiqalik arra statistikasi, holat (OYY), MES ga kirish/chiqish.

    Yozuv `id` si bo'yicha takror jimgina tashlanadi (plagin javob ololmasa qayta yuboradi). `stat` — tig' hisobi
    (`/kdt-stats` bilan bir xil yo'l), `holat` — `andon_event` (OYY oraliqlari), arrachi kirmagan paytdagi va
    begona fayl ishi — MES siz ish (`messiz_ish`). Arrachi kirgan bo'lsa MES siz kesilgan MES detallari shu
    yerda «kesildi» qilinadi (haqsiz skan)."""
    agent, machine, _post = await _arra_machine(db, authorization)
    agent_id, agent_name, machine_id = agent.id, agent.name, machine.id
    n, z = await s.qabul_qil(db, machine, agent_id, body.yozuvlar)
    uzilishlar_jami = z.uzilishlar
    await db.commit()
    # Jurnal saqlandi — qolgani qo'shimcha: xatosi (Redis, WS) javobni 500 qilmasin, aks holda plagin saqlangan
    # partiyani cheksiz qayta yuboradi. `belgila` keyingi partiyada qayta urinadi.
    belgilandi = 0
    try:
        if n.bloklandi:
            await ws_manager.publish("arra.tig", {"machine_id": machine_id, "bloklangan": True}, machine_id=machine_id)
        if n.faol:
            await s.faollik(db, machine_id)
        if n.jonli:
            await s.jonli(db, machine_id, agent_id)
        belgilandi = await s.belgila(db, machine_id, agent_id, agent_name)
    except Exception:
        log.exception("kdt-ish: jurnal saqlandi, qo'shimcha ishda xato (stanok %s)", machine_id)
        await db.rollback()
    return KdtIshNatija(
        qabul=n.qabul,
        takror=n.takror,
        buzuq=n.buzuq,
        zanjir="uzilgan" if n.uzilishlar else "ok",
        uzilishlar=uzilishlar_jami,
        oxirgi_seq=n.oxirgi_seq,
        belgilandi=belgilandi,
        xatolar=n.xatolar[:20],
    )


# ───────────────────────── plagin: ishlar navbati ─────────────────────────
class KdtIshFayl(BaseModel):
    id: int
    nom: str
    hajm: int | None
    sha256: str
    material: str


class KdtNavbatIsh(BaseModel):
    navbat: int
    order_id: int
    raqam: str
    loyiha: str
    mijoz: str
    prioritet: str
    muddat: date | None
    bugun_muddat: bool
    bajarildi: int
    jami: int
    fayllar: list[KdtIshFayl]


class KdtIshlarRead(BaseModel):
    stanok: str
    bugun: date
    ishlar: list[KdtNavbatIsh]


def _kdt_fayli(f: OrderFile) -> bool:
    meta = f.meta or {}
    return str(meta.get("guruh") or "").lower() == "saw" and Path(f.filename).suffix.lower() in KDT_KENGAYTMALAR


async def _navbat(db: SessionDep, machine: Machine, post_id: int) -> list[tuple[Order, str, int, int]]:
    """Shu arradagi ochiq ishlar — terminalning «nima keyin» ro'yxati bilan BIR XIL tartib va shart
    (`terminal.read_terminal_orders`): PRODUCTION, shu postning yoqilgan marshruti (shu stanokka yoki
    biriktirilmagan), SHOSHILINCH birinchi, keyin muddat. Tugaganlari (hamma nusxa chek/skan) tashlanadi."""
    rows = (
        await db.execute(
            select(Order, Client.full_name)
            .join(Client, Client.id == Order.client_id)
            .where(
                Order.status == OrderStatus.PRODUCTION,
                Order.is_deleted == False,  # noqa: E712
                Order.id.in_(
                    select(PartRoute.order_id).where(
                        PartRoute.post_id == post_id,
                        PartRoute.is_enabled == True,  # noqa: E712
                        PartRoute.is_deleted == False,  # noqa: E712
                        (PartRoute.machine_id == machine.id) | (PartRoute.machine_id.is_(None)),
                    )
                ),
            )
            .order_by(PRIORITY_RANK, Order.deadline.asc().nulls_last(), Order.id)
        )
    ).all()
    ids = [o.id for o, _ in rows]
    sanoq: dict[int, tuple[int, int]] = {}
    if ids:
        # ARRA da «bajarildi» = chek chiqarilgan YOKI skan qilingan nusxa (terminal kartasi bilan bir xil o'lchov)
        sanoq = {
            oid: (int(d or 0), int(t or 0))
            for oid, d, t in (
                await db.execute(
                    select(
                        PartInstance.order_id,
                        func.count(
                            func.distinct(
                                case(
                                    (
                                        (PartInstance.label_printed_at.isnot(None)) | (Scan.id.isnot(None)),
                                        PartInstance.id,
                                    )
                                )
                            )
                        ),
                        func.count(func.distinct(PartInstance.id)),
                    )
                    .join(
                        PartRoute,
                        (PartRoute.part_id == PartInstance.part_id)
                        & (PartRoute.post_id == post_id)
                        & (PartRoute.is_enabled == True)  # noqa: E712
                        & (PartRoute.is_deleted == False),  # noqa: E712
                    )
                    .outerjoin(
                        Scan,
                        (Scan.instance_id == PartInstance.id)
                        & (Scan.post_id == post_id)
                        & (Scan.is_cancelled == False)  # noqa: E712
                        & (Scan.is_deleted == False),  # noqa: E712
                    )
                    .where(PartInstance.order_id.in_(ids), PartInstance.is_deleted == False)  # noqa: E712
                    .group_by(PartInstance.order_id)
                )
            ).all()
        }
    out = []
    for o, mijoz in rows:
        d, t = sanoq.get(o.id, (0, 0))
        if t > 0 and d >= t:
            continue
        out.append((o, mijoz, d, t))
    return out


@bridge_router.get("/kdt-ishlar", response_model=KdtIshlarRead, operation_id="bridge_kdt_ishlar")
async def bridge_kdt_ishlar(db: SessionDep, authorization: str = Header(default="")) -> KdtIshlarRead:
    """Ishlar navbati (plagin «Ishlar navbati» oynasi). Plagin arrachi kirganda va har 5 daqiqada so'raydi va
    HAMMA fayllarni stanokka oldindan yuklab oladi — internet uzilsa ham ish davom etadi.

    Kunlik reja MES da yo'q — «bugungi ishlar» = shu arraga tegishli hamma ochiq ish (navbat tartibida);
    `bugun_muddat` — muddati bugun yoki o'tgan. Fayllar — MX Kroy paketidagi arra fayllari
    (`OrderFile.kind=STANOK`, `meta.guruh=saw`, KDT o'qiydigan kengaytma)."""
    _agent, machine, post = await _arra_machine(db, authorization)
    bugun = datetime.now(TASHKENT_TZ).date()
    navbat = await _navbat(db, machine, post.id)
    fayllar: dict[int, list[OrderFile]] = {}
    if navbat:
        for f in (
            await db.execute(
                select(OrderFile)
                .where(
                    OrderFile.order_id.in_([o.id for o, *_ in navbat]),
                    OrderFile.kind == FileKind.STANOK,
                    OrderFile.is_deleted == False,  # noqa: E712
                )
                .order_by(OrderFile.id)
            )
        ).scalars():
            if _kdt_fayli(f):
                fayllar.setdefault(f.order_id, []).append(f)
    ishlar = []
    for i, (o, mijoz, d, t) in enumerate(navbat, start=1):
        loyiha = o.project_name or ""
        ishlar.append(
            KdtNavbatIsh(
                navbat=i,
                order_id=o.id,
                raqam=o.number,
                loyiha=loyiha,
                mijoz=mijoz,
                prioritet=o.priority.value,
                muddat=o.deadline,
                bugun_muddat=o.deadline is not None and o.deadline <= bugun,
                bajarildi=d,
                jami=t,
                fayllar=[
                    KdtIshFayl(
                        id=f.id,
                        nom=f.filename,
                        hajm=f.size,
                        sha256=str((f.meta or {}).get("sha256") or ""),
                        # «{loyiha} {material}.xml» — material fayl nomining qolgan qismi (`/kdt-parts` qoidasi)
                        material=Path(f.filename).stem[len(loyiha) :].strip()
                        if loyiha and Path(f.filename).stem.lower().startswith(loyiha.lower())
                        else "",
                    )
                    for f in fayllar.get(o.id, [])
                ],
            )
        )
    return KdtIshlarRead(stanok=machine.name, bugun=bugun, ishlar=ishlar)


@bridge_router.get("/kdt-ishlar/{order_id}/fayl/{file_id}", operation_id="bridge_kdt_ish_fayl")
async def bridge_kdt_ish_fayl(
    db: SessionDep, order_id: int, file_id: int, authorization: str = Header(default="")
) -> FileResponse:
    """KDT ish fayli. Faqat shu arraning navbatidagi buyurtmaniki (boshqa stanok/tugagan buyurtma — 404)."""
    _agent, machine, post = await _arra_machine(db, authorization)
    f = await db.get(OrderFile, file_id)
    if f is None or f.is_deleted or f.order_id != order_id or f.kind != FileKind.STANOK or not _kdt_fayli(f):
        raise HTTPException(status_code=404, detail="KDT fayli MES da yo'q.")
    if order_id not in {o.id for o, *_ in await _navbat(db, machine, post.id)}:
        raise HTTPException(status_code=404, detail="Bu buyurtma shu arraning navbatida emas.")
    root = upload_root().resolve()
    path = (root / f.path).resolve()
    if not path.is_relative_to(root) or not path.is_file():
        raise HTTPException(status_code=404, detail="Fayl serverda topilmadi.")
    sha = str((f.meta or {}).get("sha256") or "")
    return FileResponse(
        path,
        media_type="application/xml" if path.suffix.lower() == ".xml" else "application/octet-stream",
        filename=f.filename,
        headers={"ETag": f'"{sha}"'} if sha else None,
    )


# ───────────────────── MES cheklari oldindan (stanok MES siz ishlasa ham MES cheki chiqsin) ─────────────────────
#: Bir so'rovda ko'pi bilan shuncha chek (bitta render ~10 ms). Plagin qolganini keyingi aylanishda oladi.
OLDINDAN_CHEK_LIMIT = 300


class OldindanChek(BaseModel):
    qr: str
    #: `render_label_png` — SANASIZ (`printed_at=None`), base64
    png: str


class OldindanSana(BaseModel):
    """Sana chekda qayerga yoziladi (`labels.SANA_JOYI`): o'ng-yuqori langar, mm."""

    x: float
    y: float
    mm: float


class OldindanQoldiq(BaseModel):
    """Omborga kutilayotgan MX bo'lagi — stanokdagi qoldiq chekining QR'i.

    `qr` — ATX yorlig'i; bo'sh bo'lsa chekka `barkod` (MX shtrix-kodi) yoziladi.
    """

    barkod: str
    qr: str = ""
    uzunlik: float
    eni: float
    material: str = ""
    loyiha: str = ""
    list_no: int = 0
    labellar: list[int] = Field(default_factory=list)


class OldindanRead(BaseModel):
    order_number: str
    sana: OldindanSana
    cheklar: list[OldindanChek]
    #: omborga qoladigan qoldiqlar (egasi 2026-12-18) — list tugaganda plagin shu QR bilan «QOLDIQ» chekini chiqaradi
    qoldiqlar: list[OldindanQoldiq] = Field(default_factory=list)


@bridge_router.get("/kdt-cheklar-oldindan", response_model=OldindanRead, operation_id="bridge_kdt_cheklar_oldindan")
async def bridge_kdt_cheklar_oldindan(
    db: SessionDep, file: str, order: str | None = None, authorization: str = Header(default="")
) -> OldindanRead:
    """KDT ish faylining chek chiqmagan nusxalari uchun MES ning O'ZI chizgan cheklar (egasi, 2026-12-17:
    «MES yoqilmasdan ishlansa ham stanokdan MES tizimimiz qabul qiladigan chek chiqishi kerak»).

    Plagin MES ochiq paytda navbatdagi fayllar uchun oladi va saqlaydi. Keyin arrachi MES ga kirmasdan MES detalini
    kessa — aynan shu chek chiqadi (QR — o'sha nusxa, kromka/eskiz/teshik — MES dagidek), sanani plagin kesilgan vaqt
    bilan `sana` joyiga yozadi. Chek chiqqani (`label_printed_at`) bu yerda BELGILANMAYDI — u jurnal kelganda
    (`service._belgila_bitta`, stanokdagi chek QR'i bo'yicha). Fayl/buyurtma tanlash — `kdt-parts` bilan bir xil.

    `qoldiqlar` (egasi, 2026-12-18): shu buyurtmaning omborga kutilayotgan MX bo'laklari. List tugaganda plagin
    «QOLDIQ» chekini shu QR (ATX yorlig'i, bo'lmasa MX shtrix-kodi) bilan chiqaradi va `qoldiq` yozuvini yuboradi
    (`service._qoldiq`).
    """
    import base64

    from starlette.concurrency import run_in_threadpool

    from app.api.routes.bridge_agents import bridge_kdt_parts
    from app.services.labels import SANA_JOYI, load_label_data, render_label_png

    royxat = await bridge_kdt_parts(db, file=file, order=order, authorization=authorization)
    qrlar = [n.qr_text for p in royxat.parts for n in p.instances if not n.printed][:OLDINDAN_CHEK_LIMIT]
    idlar: dict[str, int] = {}
    if qrlar:
        for qr_text, inst_id in (
            await db.execute(
                select(PartInstance.qr_text, PartInstance.id).where(
                    PartInstance.qr_text.in_(qrlar),
                    PartInstance.is_deleted == False,  # noqa: E712
                )
            )
        ).all():
            idlar[qr_text] = inst_id
    cheklar: list[OldindanChek] = []
    for qr in qrlar:
        inst_id = idlar.get(qr)
        data = await load_label_data(db, inst_id) if inst_id is not None else None
        if data is None:
            continue
        data.printed_at = None
        png = await run_in_threadpool(render_label_png, data)  # CPU ish — event loop to'smasin
        cheklar.append(OldindanChek(qr=qr, png=base64.b64encode(png).decode()))
    qoldiqlar = [OldindanQoldiq(**q) for q in await s.oldindan_qoldiqlar(db, royxat.order_number)]
    return OldindanRead(
        order_number=royxat.order_number,
        sana=OldindanSana(x=SANA_JOYI[0], y=SANA_JOYI[1], mm=SANA_JOYI[2]),
        cheklar=cheklar,
        qoldiqlar=qoldiqlar,
    )


# ───────────────────────── moliya: MES siz ish ─────────────────────────
class MessizRead(BaseModel):
    model_config = ConfigDict(from_attributes=True)

    id: int
    machine_id: int
    stanok: str = ""
    turi: str
    employee_id: int | None
    hodim: str | None = None
    kun: date
    dan: datetime
    gacha: datetime
    list_soni: int
    detal_soni: int
    m2: Decimal
    mes_list_soni: int
    mes_detal_soni: int
    mes_m2: Decimal
    fayllar: list[str]
    summa: Decimal
    stavkasiz: bool
    tolangan: Decimal = Decimal(0)
    qoldiq: Decimal = Decimal(0)
    #: egasiz | ochiq | vedomostda | ushlandi | tolangan | kechirildi
    holat: str = ""
    kechirish_izoh: str | None = None


async def _oqi(db: SessionDep, rows: list[MessizIsh]) -> list[MessizRead]:
    ids = [q.id for q in rows]
    toldi = await s.tolangan(db, ids)
    holat = await s.holat_xulosa(db, ids)
    stanok = {m.id: m.name for m in (await db.execute(select(Machine))).scalars()}
    hodim = {
        e.id: e.full_name
        for e in (
            await db.execute(select(Employee).where(Employee.id.in_({q.employee_id for q in rows if q.employee_id})))
        ).scalars()
    }
    out = []
    for q in rows:
        t = toldi.get(q.id, Decimal(0))
        out.append(
            MessizRead.model_validate(q).model_copy(
                update={
                    "stanok": stanok.get(q.machine_id, ""),
                    "hodim": hodim.get(q.employee_id or 0),
                    "tolangan": t,
                    "qoldiq": max(Decimal(0), q.summa - t),
                    "holat": holat.get(q.id, ""),
                }
            )
        )
    return out


@router.get("", response_model=list[MessizRead], operation_id="messiz_ishlar")
async def messiz_ishlar(
    db: SessionDep, _: KassaUser, dan: date | None = None, gacha: date | None = None, employee_id: int | None = None
) -> list[MessizRead]:
    """MES siz qilingan ish ro'yxati (kassa ham ko'radi — arrachi pulni kassaga to'lashi mumkin)."""
    q = select(MessizIsh).where(MessizIsh.is_deleted == False)  # noqa: E712
    if dan is not None:
        q = q.where(MessizIsh.kun >= dan)
    if gacha is not None:
        q = q.where(MessizIsh.kun <= gacha)
    if employee_id is not None:
        q = q.where(MessizIsh.employee_id == employee_id)
    rows = list((await db.execute(q.order_by(MessizIsh.kun.desc(), MessizIsh.id.desc()).limit(500))).scalars())
    return await _oqi(db, rows)


class MessizStavkaRead(BaseModel):
    model_config = ConfigDict(from_attributes=True)

    id: int
    turi: str
    birlik: str
    narx: Decimal
    amal_boshi: date
    #: Bo'lsa — faqat shu arrachiga (chora / shtraf), aks holda hammaga
    employee_id: int | None = None
    hodim: str | None = None


class MessizStavkaIn(BaseModel):
    turi: Literal["kirmasdan", "begona"]
    #: `mes_*` — MES siz kesilgan MES buyurtmasi detallari: stavka yo'q bo'lsa 0 (egasi: ushlanmaydi), narx faqat chora
    birlik: Literal["m2", "detal", "list", "mes_m2", "mes_detal", "mes_list"]
    narx: Annotated[Decimal, Field(ge=0, le=Decimal(10) ** 9)]
    amal_boshi: date
    #: Faqat shu arrachiga (qayta-qayta MES ga kirmay ishlaganga chora); bo'sh — hammaga
    employee_id: int | None = None


async def _stavka_oqi(db: SessionDep, rows: list[MessizStavka]) -> list[MessizStavkaRead]:
    ids = {x.employee_id for x in rows if x.employee_id}
    nom = (
        {e.id: e.full_name for e in (await db.execute(select(Employee).where(Employee.id.in_(ids)))).scalars()}
        if ids
        else {}
    )
    return [MessizStavkaRead.model_validate(x).model_copy(update={"hodim": nom.get(x.employee_id or 0)}) for x in rows]


@router.get("/stavkalar", response_model=list[MessizStavkaRead], operation_id="messiz_stavkalar")
async def messiz_stavkalar(db: SessionDep, _: MoliyaUser) -> list[MessizStavkaRead]:
    rows = (
        await db.execute(
            select(MessizStavka)
            .where(MessizStavka.is_deleted == False)  # noqa: E712
            .order_by(MessizStavka.turi, MessizStavka.birlik, MessizStavka.amal_boshi.desc())
        )
    ).scalars()
    return await _stavka_oqi(db, list(rows))


@router.post("/stavkalar", response_model=MessizStavkaRead, operation_id="messiz_stavka_qosh")
async def messiz_stavka_qosh(
    db: SessionDep, user: MoliyaUser, body: MessizStavkaIn, request: Request
) -> MessizStavkaRead:
    """Stavka shu sanadan (tarix). Birliklar: `m2`, `detal`, `list` — begona fayl ishi; `mes_m2`, `mes_detal`,
    `mes_list` — MES siz kesilgan MES buyurtmasi (u MES da baribir «kesildi» bo'ladi, narxi alohida, 0 ham bo'ladi).
    Hali qotmagan MES siz ishlar yangi stavka bilan qayta baholanadi."""
    try:
        x = await s.stavka_qosh(db, body.turi, body.birlik, body.narx, body.amal_boshi, user.id, body.employee_id)
    except s.MessizXato as e:
        await db.rollback()
        raise HTTPException(status_code=422, detail=" · ".join(e.xatolar)) from e
    log_action(
        db,
        module="messiz_ish",
        action="stavka",
        user_id=user.id,
        message=f"{x.turi}/{x.birlik}: {x.narx} so'm, {x.amal_boshi} dan"
        + (f" (hodim #{x.employee_id})" if x.employee_id else ""),
        ip=client_ip(request),
    )
    await db.commit()
    return (await _stavka_oqi(db, [x]))[0]


class KechirishIn(BaseModel):
    izoh: Annotated[str, Field(min_length=3, max_length=300)]


async def _qator(db: SessionDep, messiz_id: int) -> MessizIsh:
    q = await db.get(MessizIsh, messiz_id, with_for_update=True)
    if q is None or q.is_deleted:
        raise HTTPException(status_code=404, detail="MES siz ish topilmadi")
    return q


@router.post("/{messiz_id}/kechir", response_model=MessizRead, operation_id="messiz_kechir")
async def messiz_kechir(
    db: SessionDep, user: DirektorUser, messiz_id: int, body: KechirishIn, request: Request
) -> MessizRead:
    """Direktor kechiradi (izoh bilan) — ushlanmaydi. Tasdiqlangan vedomostga kirgani kechirilmaydi."""
    q = await _qator(db, messiz_id)
    holat = (await s.holat_xulosa(db, [q.id])).get(q.id)
    if holat in ("ushlandi", "kechirildi"):
        raise HTTPException(status_code=422, detail=f"Bu yozuv allaqachon {holat}")
    if holat == "vedomostda":
        raise HTTPException(status_code=422, detail="Yozuv qoralama vedomostda — avval vedomostni bekor qiling")
    now = datetime.now(TASHKENT_TZ)
    q.kechirildi_at, q.kechirgan_id, q.kechirish_izoh, q.qotirilgan_at = now, user.id, body.izoh.strip(), now
    log_action(
        db,
        module="messiz_ish",
        action="kechirildi",
        user_id=user.id,
        employee_id=q.employee_id,
        entity_type="messiz_ish",
        entity_id=q.id,
        message=f"MES siz ish #{q.id} kechirildi ({q.summa} so'm): {body.izoh.strip()}",
        ip=client_ip(request),
    )
    await db.commit()
    return (await _oqi(db, [q]))[0]


class EgasiIn(BaseModel):
    employee_id: int


@router.post("/{messiz_id}/egasi", response_model=MessizRead, operation_id="messiz_egasi")
async def messiz_egasi(
    db: SessionDep, user: DirektorUser, messiz_id: int, body: EgasiIn, request: Request
) -> MessizRead:
    """Egasiz MES siz ish (KDT kirilmasdan yopilgan, keyin hech kim kirmagan) — direktor egasini belgilaydi."""
    q = await _qator(db, messiz_id)
    if q.employee_id is not None:
        raise HTTPException(status_code=422, detail="Bu yozuvning egasi bor")
    e = await db.get(Employee, body.employee_id)
    if e is None or e.is_deleted:
        raise HTTPException(status_code=404, detail="Hodim topilmadi")
    q.employee_id, q.yopilgan_at, q.kun = e.id, datetime.now(TASHKENT_TZ), datetime.now(TASHKENT_TZ).date()
    await s.narxla(db, q)
    log_action(
        db,
        module="messiz_ish",
        action="egasi",
        user_id=user.id,
        employee_id=e.id,
        entity_type="messiz_ish",
        entity_id=q.id,
        message=f"MES siz ish #{q.id} egasi: {e.full_name}",
        ip=client_ip(request),
    )
    await db.commit()
    return (await _oqi(db, [q]))[0]


class MessizTolovIn(BaseModel):
    hisob: Literal["naqd", "karta", "bank"]
    summa: Annotated[Decimal, Field(gt=0, le=Decimal(10) ** 12)]
    izoh: Annotated[str, Field(max_length=200)] = ""


@router.post("/{messiz_id}/tolov", response_model=MessizRead, operation_id="messiz_tolov")
async def messiz_tolov(
    db: SessionDep, user: KassaUser, messiz_id: int, body: MessizTolovIn, request: Request
) -> MessizRead:
    """Arrachi MES siz ish uchun kassaga to'ladi — kirim orderi (`maqsad='messiz'`), shu summa ish haqidan
    ushlanmaydi. Tasdiqlangan vedomostda ushlangan yoki kechirilgan ishga to'lov olinmaydi."""
    if await s.schyot(db) is None:
        raise HTTPException(
            status_code=422,
            detail="Buxgalter MES siz ish schyotini hali tasdiqlamagan (Buxgalteriya → Qoidalar → «messiz») — "
            "shungacha summa hodim qarzi bo'lib turadi, to'lov olinmaydi.",
        )
    q = await _qator(db, messiz_id)
    holat = (await s.holat_xulosa(db, [q.id])).get(q.id)
    if holat in ("ushlandi", "kechirildi", "tolangan", "ushlanmaydi"):
        raise HTTPException(status_code=422, detail=f"Bu yozuv {holat} — to'lov olinmaydi")
    qoldiq = q.summa - (await s.tolangan(db, [q.id])).get(q.id, Decimal(0))
    if body.summa > qoldiq + Decimal("0.5"):
        raise HTTPException(status_code=422, detail=f"Qoldiq {qoldiq} so'm — undan ko'p olib bo'lmaydi")
    hodim = await db.get(Employee, q.employee_id) if q.employee_id else None
    try:
        natija = await kassa.kirim(
            db,
            maqsad="messiz",
            tolovlar=[kassa.Tolov(hisob_kod=body.hisob, summa=body.summa)],
            user_id=user.id,
            kontragent=hodim.full_name if hodim else "MES siz ish",
            izoh=(f"MES siz ish #{q.id} ({q.kun})" + (f" · {body.izoh.strip()}" if body.izoh.strip() else ""))[:300],
        )
    except kassa.KassaXato as e:
        await db.rollback()
        raise HTTPException(status_code=422, detail=" · ".join(e.xatolar)) from e
    for o in natija.orderlar:
        db.add(MessizTolov(kassa_order_id=o.id, messiz_ish_id=q.id))
    log_action(
        db,
        module="messiz_ish",
        action="tolov",
        user_id=user.id,
        employee_id=q.employee_id,
        entity_type="messiz_ish",
        entity_id=q.id,
        message=f"MES siz ish #{q.id}: {body.summa} so'm kassaga to'landi ({natija.orderlar[0].no})",
        ip=client_ip(request),
    )
    await db.commit()
    return (await _oqi(db, [q]))[0]


class ZanjirRead(BaseModel):
    machine_id: int
    stanok: str
    oxirgi_seq: int
    uzilishlar: int
    oxirgi_uzilish_at: datetime | None
    oxirgi_uzilish: str | None
    oxirgi_qabul_at: datetime | None
    oxirgi_yozuv_at: datetime | None
    #: Stanok jurnali 2 soatdan beri kelmayapti (arrachi kirmagan yoki internet yo'q)
    jim: bool


@router.get("/zanjir", response_model=list[ZanjirRead], operation_id="messiz_zanjir")
async def messiz_zanjir(db: SessionDep, _: MoliyaUser) -> list[ZanjirRead]:
    """KDT stanoklari jurnali: uzilishlar (stanokda jurnal o'chirilgan/tahrirlangan) va oxirgi qabul."""
    nom = {m.id: m.name for m in (await db.execute(select(Machine))).scalars()}
    now = datetime.now(TASHKENT_TZ)
    out = []
    for z in (await db.execute(select(KdtZanjir).order_by(KdtZanjir.machine_id))).scalars():
        out.append(
            ZanjirRead(
                machine_id=z.machine_id,
                stanok=nom.get(z.machine_id, ""),
                oxirgi_seq=z.oxirgi_seq,
                uzilishlar=z.uzilishlar,
                oxirgi_uzilish_at=z.oxirgi_uzilish_at,
                oxirgi_uzilish=z.oxirgi_uzilish,
                oxirgi_qabul_at=z.oxirgi_qabul_at,
                oxirgi_yozuv_at=await s.oxirgi_yozuv_vaqti(db, z.machine_id),
                jim=z.oxirgi_qabul_at is None or now - z.oxirgi_qabul_at > timedelta(hours=2),
            )
        )
    return out


# ───────────────────────── moliya: hodim qarzi ─────────────────────────
class HodimQarziRead(BaseModel):
    employee_id: int
    hodim: str
    #: MES siz ish qatorlari / ulardan MES ga kirmay ishlagan davrlar (chora uchun) / begona fayl kunlari
    ishlar: int
    kirmasdan: int
    begona: int
    #: MES siz kesilgan MES buyurtmasi detallari (ushlanmaydi) va begona detallar
    mes_detal: int
    detal: int
    oxirgi_kun: date | None
    summa: Decimal
    tolangan: Decimal
    ushlangan: Decimal
    kechirilgan: Decimal
    #: Hali to'lanmagan va ushlanmagan — hodimning bo'ynida
    qoldiq: Decimal


class HodimlarRead(BaseModel):
    #: Buxgalter tasdiqlagan schyot (`BuxQoida` «messiz»). `null` — hali tasdiqlanmagan: hech narsa ushlanmaydi va
    #: kassaga olinmaydi, summa hodim qarzi bo'lib turadi (egasining qarori 2026-12-17)
    schyot: str | None
    hodimlar: list[HodimQarziRead]


@router.get("/hodimlar", response_model=HodimlarRead, operation_id="messiz_hodimlar")
async def messiz_hodimlar(db: SessionDep, _: KassaUser, employee_id: int | None = None) -> HodimlarRead:
    """Hodim bo'yicha MES siz ish: kim, necha marta, qancha — «aynan qaysi hodim qilgan bo'lsa shuning jadvalida»."""
    rows = await s.hodim_qarzlari(db, employee_id)
    nom = (
        {
            e.id: e.full_name
            for e in (
                await db.execute(select(Employee).where(Employee.id.in_({r.employee_id for r in rows})))
            ).scalars()
        }
        if rows
        else {}
    )
    return HodimlarRead(
        schyot=await s.schyot(db),
        hodimlar=[
            HodimQarziRead(
                employee_id=r.employee_id,
                hodim=nom.get(r.employee_id, ""),
                ishlar=r.ishlar,
                kirmasdan=r.kirmasdan,
                begona=r.begona,
                mes_detal=r.mes_detal,
                detal=r.detal,
                oxirgi_kun=r.oxirgi_kun,
                summa=r.summa,
                tolangan=r.tolangan,
                ushlangan=r.ushlangan,
                kechirilgan=r.kechirilgan,
                qoldiq=r.qoldiq,
            )
            for r in rows
        ],
    )


# ───────────────────────── cheklar: qidirish va qayta chiqarish ─────────────────────────
chek_router = APIRouter(prefix="/kdt-cheklar", tags=["kdt-cheklar"])
ChekUser = Annotated[
    User,
    Depends(require_roles(UserRole.ADMIN, UserRole.DIRECTOR, UserRole.MANAGER, UserRole.TEXNOLOG, UserRole.MOLIYACHI)),
]


class ChekRead(BaseModel):
    id: int
    machine_id: int
    stanok: str
    seq: int
    vaqt: datetime
    #: Chekdagi QR (MES nusxasi QR'i yoki `MXKDT:<id>`); `null` — eski yozuv, chek MES dan chizib chiqariladi
    chek: str | None
    #: `mes` — MES nusxasi QR'i bor; `kdt` — plagin o'z cheki; `yoq` — yozuvda chek yo'q
    chek_turi: Literal["mes", "kdt", "yoq"]
    mes: bool
    arrachi_id: int | None
    fayl: str
    detal_id: str
    uzunlik: float
    eni: float
    material: str
    qalinlik: float
    buyurtma: str
    label: int
    natija: str | None


def _chek_read(y: Any, stanok: str) -> ChekRead:
    m = y.malumot or {}
    chek = y.chek
    return ChekRead(
        id=y.id,
        machine_id=y.machine_id,
        stanok=stanok,
        seq=y.seq,
        vaqt=y.vaqt,
        chek=chek,
        chek_turi="yoq" if not chek else "kdt" if chek.startswith(s.CHEK_PREFIKS) else "mes",
        mes=y.mes,
        arrachi_id=y.arrachi_id,
        fayl=str(m.get("fayl") or "")[:200],
        detal_id=str(m.get("detal_id") or "")[:50],
        uzunlik=s._son(m.get("uzunlik")),
        eni=s._son(m.get("eni")),
        material=str(m.get("material") or "")[:100],
        qalinlik=s._son(m.get("qalinlik")),
        buyurtma=str(m.get("buyurtma") or "")[:50],
        label=s._int(m.get("label")) or 0,
        natija=y.natija,
    )


@chek_router.get("", response_model=list[ChekRead], operation_id="kdt_cheklar")
async def kdt_cheklar(
    db: SessionDep,
    _: ChekUser,
    q: str = "",
    machine_id: int | None = None,
    dan: date | None = None,
    gacha: date | None = None,
) -> list[ChekRead]:
    """KDT da kesilgan detallar va ularning cheklari (MES siz va begona fayllar ham — egasining qarori 2026-12-17).

    `q`: chekdagi QR (skaner bilan), `№` raqami (jurnal `seq`), buyurtma raqami yoki fayl nomining bir qismi."""
    from app.modules.kdt_ish.models import KdtIshYozuv

    so = select(KdtIshYozuv).where(KdtIshYozuv.tur == "detal", KdtIshYozuv.is_deleted == False)  # noqa: E712
    if machine_id is not None:
        so = so.where(KdtIshYozuv.machine_id == machine_id)
    if dan is not None:
        so = so.where(KdtIshYozuv.vaqt >= datetime.combine(dan, datetime.min.time(), TASHKENT_TZ))
    if gacha is not None:
        so = so.where(KdtIshYozuv.vaqt < datetime.combine(gacha + timedelta(days=1), datetime.min.time(), TASHKENT_TZ))
    q = q.strip()
    if q:
        raqam = q.lstrip("№ ").strip()
        shartlar = [
            KdtIshYozuv.chek == q,
            KdtIshYozuv.yozuv_id == q.removeprefix(s.CHEK_PREFIKS),
            KdtIshYozuv.malumot["buyurtma"].astext == q,
            KdtIshYozuv.malumot["fayl"].astext.ilike(f"%{q}%"),
        ]
        if raqam.isdigit():
            shartlar.append(KdtIshYozuv.seq == int(raqam))
        so = so.where(or_(*shartlar))
    rows = list((await db.execute(so.order_by(KdtIshYozuv.vaqt.desc(), KdtIshYozuv.id.desc()).limit(200))).scalars())
    nom = {m.id: m.name for m in (await db.execute(select(Machine))).scalars()}
    return [_chek_read(y, nom.get(y.machine_id, "")) for y in rows]


class ChekChiqarNatija(BaseModel):
    chek: str
    #: `mes` — MES cheki (nusxa yorlig'i) navbatga qo'yildi; `kdt` — KDT cheki chizildi va navbatga qo'yildi
    turi: Literal["mes", "kdt"]
    printer: str


@chek_router.post("/{yozuv_id}/chiqar", response_model=ChekChiqarNatija, operation_id="kdt_chek_chiqar")
async def kdt_chek_chiqar(db: SessionDep, user: ChekUser, yozuv_id: int, request: Request) -> ChekChiqarNatija:
    """Chekni o'sha stanok printeriga qayta chiqaradi. MES nusxasi QR'i bo'lsa — rasmiy MES yorlig'i
    (`print_label`), aks holda KDT cheki (`chek.render_chek_png`) shu yerda chiziladi."""
    import base64

    from app.core.utils import queue
    from app.modules.kdt_ish.chek import ChekData, render_chek_png
    from app.modules.kdt_ish.models import KdtIshYozuv
    from app.tasks import NoPrinterBound, _print_job, print_queue_key, require_printer

    y = await db.get(KdtIshYozuv, yozuv_id)
    if y is None or y.is_deleted or y.tur != "detal":
        raise HTTPException(status_code=404, detail="Bu detal yozuvi topilmadi")
    machine = await db.get(Machine, y.machine_id)
    try:
        agent = await require_printer(db, y.machine_id)
    except NoPrinterBound as e:
        raise HTTPException(
            status_code=422,
            detail="Bu stanokka MES printer agenti biriktirilmagan — chekni stanokdagi plagindan "
            "(«MebeliX» → «Cheklar») chiqaring.",
        ) from e
    if queue.pool is None:
        raise HTTPException(status_code=503, detail="Chop etish navbati ishlamayapti — keyinroq urinib ko'ring.")
    m = y.malumot or {}
    chek = y.chek or ""
    nusxa = None
    if chek and not chek.startswith(s.CHEK_PREFIKS):
        nusxa = await db.scalar(
            select(PartInstance.id).where(PartInstance.qr_text == chek, PartInstance.is_deleted == False)  # noqa: E712
        )
    if nusxa is not None:
        await queue.enqueue("print_label", nusxa, agent.id)
        turi: Literal["mes", "kdt"] = "mes"
    else:
        qr = chek or f"{s.CHEK_PREFIKS}{y.yozuv_id}"
        arrachi = await db.get(Employee, y.arrachi_id) if y.arrachi_id else None
        # MES buyurtmasi detali bo'lsa — nom, loyiha, tekstura MES dan (chek MES chekiga yaqin chiqsin)
        detal, loyiha = None, ""
        buyurtma, label = str(m.get("buyurtma") or "").strip(), s._int(m.get("label")) or 0
        if buyurtma and label:
            buy = await db.scalar(select(Order).where(Order.number == buyurtma, Order.is_deleted == False))  # noqa: E712
            if buy is not None:
                loyiha = buy.project_name or ""
                detal = await db.scalar(
                    select(Part)
                    .where(Part.order_id == buy.id, Part.label_num == label, Part.is_deleted == False)  # noqa: E712
                    .limit(1)
                )
        png = render_chek_png(
            ChekData(
                qr=qr,
                seq=y.seq,
                vaqt=y.vaqt.astimezone(TASHKENT_TZ),
                stanok=machine.name if machine else "",
                uzunlik=s._son(m.get("uzunlik")),
                eni=s._son(m.get("eni")),
                material=str(m.get("material") or ""),
                qalinlik=s._son(m.get("qalinlik")),
                fayl=str(m.get("fayl") or ""),
                buyurtma=str(m.get("buyurtma") or ""),
                label=s._int(m.get("label")) or 0,
                mesniki=s._mesniki(m),
                mes_siz=not y.mes,
                arrachi=arrachi.full_name if arrachi else "",
                nom=detal.name if detal else "",
                loyiha=loyiha,
                soni=detal.count if detal else 0,
                tekstura=bool(detal.txt) if detal else False,
            )
        )
        redis: Any = queue.pool  # ArqRedis; `tasks._enqueue` bilan bir xil LPUSH (redis tiplari Awaitable|int)
        await redis.lpush(print_queue_key(agent.id), _print_job(y.id, base64.b64encode(png).decode()))
        chek, turi = qr, "kdt"
    log_action(
        db,
        module="print",
        action="kdt_chek_qayta",
        user_id=user.id,
        entity_type="kdt_ish_yozuv",
        entity_id=y.id,
        message=f"KDT cheki qayta chiqarildi: № {y.seq} ({chek})",
        ip=client_ip(request),
    )
    await db.commit()
    nomi = await db.scalar(select(BridgeAgent.name).where(BridgeAgent.id == agent.id))
    return ChekChiqarNatija(chek=chek, turi=turi, printer=nomi or f"agent #{agent.id}")
