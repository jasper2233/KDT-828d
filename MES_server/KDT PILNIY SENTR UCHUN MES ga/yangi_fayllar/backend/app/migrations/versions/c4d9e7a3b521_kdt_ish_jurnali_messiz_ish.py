"""KDT pilniy sentr plagini: ish jurnali, MES siz qilingan ish, ish haqidan ushlanma (egasining qarori 2026-12-17)

`kdt_ish_yozuv` — plagin jurnali (zanjir xeshi bilan), `kdt_zanjir` — stanok zanjirining oxirgi nuqtasi va
uzilishlar. `messiz_ish` — MES siz qilingan ish (kirilmasdan yoki begona fayl), `messiz_stavka` — uning narxi
(moliya), `messiz_tolov` — kassa orderi bog'i. `kdt_haqsiz_skan` — MES siz kesilgan MES detali uchun progress
skani (ish haqiga kirmaydi). `ish_haqi_ushlanma` — vedomostdagi ushlanma.

Revision ID: c4d9e7a3b521
Revises: b7f1c3e85a20
Create Date: 2026-12-17

"""

from collections.abc import Sequence
from typing import Union

import sqlalchemy as sa
from alembic import op
from sqlalchemy.dialects import postgresql

# revision identifiers, used by Alembic.
revision: str = "c4d9e7a3b521"
down_revision: Union[str, None] = "b7f1c3e85a20"
branch_labels: Union[str, Sequence[str], None] = None
depends_on: Union[str, Sequence[str], None] = None


def _base() -> list[sa.Column]:
    return [
        sa.Column("id", sa.Integer(), autoincrement=True, nullable=False),
        sa.Column(
            "created_at", sa.DateTime(timezone=True), server_default=sa.text("current_timestamp(0)"), nullable=False
        ),
        sa.Column("updated_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("deleted_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("is_deleted", sa.Boolean(), nullable=False),
    ]


def upgrade() -> None:
    op.create_table(
        "kdt_ish_yozuv",
        sa.Column("machine_id", sa.Integer(), nullable=False),
        sa.Column("agent_id", sa.Integer(), nullable=True),
        sa.Column("yozuv_id", sa.String(length=32), nullable=False),
        sa.Column("seq", sa.BigInteger(), nullable=False),
        sa.Column("vaqt", sa.DateTime(timezone=True), nullable=False),
        sa.Column("tur", sa.String(length=20), nullable=False),
        sa.Column("mes", sa.Boolean(), nullable=False),
        sa.Column("arrachi_id", sa.Integer(), nullable=True),
        sa.Column("xesh", sa.String(length=32), nullable=False),
        sa.Column("oldingi", sa.String(length=32), nullable=False),
        sa.Column("zanjir_ok", sa.Boolean(), nullable=False),
        sa.Column("malumot", postgresql.JSONB(astext_type=sa.Text()), nullable=False),
        sa.Column("natija", sa.String(length=300), nullable=True),
        sa.Column("chek", sa.String(length=120), nullable=True),
        *_base(),
        sa.ForeignKeyConstraint(["machine_id"], ["machine.id"]),
        sa.ForeignKeyConstraint(["agent_id"], ["bridge_agent.id"]),
        sa.PrimaryKeyConstraint("id"),
    )
    op.create_index("ux_kdt_ish_yozuv", "kdt_ish_yozuv", ["machine_id", "yozuv_id"], unique=True)
    op.create_index("ix_kdt_ish_yozuv_seq", "kdt_ish_yozuv", ["machine_id", "seq"])
    op.create_index("ix_kdt_ish_yozuv_vaqt", "kdt_ish_yozuv", ["machine_id", "vaqt"])
    op.create_index(
        "ix_kdt_ish_yozuv_belgilash",
        "kdt_ish_yozuv",
        ["machine_id", "seq"],
        postgresql_where=sa.text("tur = 'detal' AND NOT mes AND natija IS NULL"),
    )
    op.create_index("ix_kdt_ish_yozuv_chek", "kdt_ish_yozuv", ["chek"], postgresql_where=sa.text("chek IS NOT NULL"))

    op.create_table(
        "kdt_zanjir",
        sa.Column("machine_id", sa.Integer(), nullable=False),
        sa.Column("oxirgi_seq", sa.BigInteger(), nullable=False),
        sa.Column("oxirgi_xesh", sa.String(length=32), nullable=False),
        sa.Column("uzilishlar", sa.Integer(), nullable=False),
        sa.Column("oxirgi_uzilish_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("oxirgi_uzilish", sa.String(length=300), nullable=True),
        sa.Column("oxirgi_qabul_at", sa.DateTime(timezone=True), nullable=True),
        *_base(),
        sa.ForeignKeyConstraint(["machine_id"], ["machine.id"]),
        sa.PrimaryKeyConstraint("id"),
        sa.UniqueConstraint("machine_id"),
    )

    op.create_table(
        "messiz_ish",
        sa.Column("machine_id", sa.Integer(), nullable=False),
        sa.Column("turi", sa.String(length=10), nullable=False),
        sa.Column("employee_id", sa.Integer(), nullable=True),
        sa.Column("kun", sa.Date(), nullable=False),
        sa.Column("dan", sa.DateTime(timezone=True), nullable=False),
        sa.Column("gacha", sa.DateTime(timezone=True), nullable=False),
        sa.Column("list_soni", sa.Integer(), nullable=False),
        sa.Column("detal_soni", sa.Integer(), nullable=False),
        sa.Column("m2", sa.Numeric(precision=12, scale=3), nullable=False),
        sa.Column("mes_list_soni", sa.Integer(), nullable=False),
        sa.Column("mes_detal_soni", sa.Integer(), nullable=False),
        sa.Column("mes_m2", sa.Numeric(precision=12, scale=3), nullable=False),
        sa.Column("fayllar", postgresql.JSONB(astext_type=sa.Text()), nullable=False),
        sa.Column("summa", sa.Numeric(precision=16, scale=2), nullable=False),
        sa.Column("stavkasiz", sa.Boolean(), nullable=False),
        sa.Column("yopilgan_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("kirish_yozuv_id", sa.String(length=32), nullable=True),
        sa.Column("qotirilgan_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("kechirildi_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("kechirgan_id", sa.Integer(), nullable=True),
        sa.Column("kechirish_izoh", sa.String(length=300), nullable=True),
        *_base(),
        sa.CheckConstraint("turi IN ('kirmasdan', 'begona')", name="ck_messiz_ish_turi"),
        sa.ForeignKeyConstraint(["machine_id"], ["machine.id"]),
        sa.ForeignKeyConstraint(["employee_id"], ["employee.id"]),
        sa.ForeignKeyConstraint(["kechirgan_id"], ["user.id"]),
        sa.PrimaryKeyConstraint("id"),
    )
    op.create_index(
        "ix_messiz_ish_ochiq",
        "messiz_ish",
        ["machine_id", "turi"],
        postgresql_where=sa.text("qotirilgan_at IS NULL AND NOT is_deleted"),
    )
    op.create_index("ix_messiz_ish_hodim", "messiz_ish", ["employee_id", "kun"])

    op.create_table(
        "messiz_stavka",
        sa.Column("turi", sa.String(length=10), nullable=False),
        sa.Column("birlik", sa.String(length=10), nullable=False),
        sa.Column("narx", sa.Numeric(precision=14, scale=2), nullable=False),
        sa.Column("amal_boshi", sa.Date(), nullable=False),
        sa.Column("employee_id", sa.Integer(), nullable=True),
        sa.Column("yozgan_id", sa.Integer(), nullable=True),
        *_base(),
        sa.CheckConstraint("narx >= 0", name="ck_messiz_stavka_narx"),
        sa.CheckConstraint("turi IN ('kirmasdan', 'begona')", name="ck_messiz_stavka_turi"),
        sa.CheckConstraint(
            "birlik IN ('m2', 'detal', 'list', 'mes_m2', 'mes_detal', 'mes_list')", name="ck_messiz_stavka_birlik"
        ),
        sa.ForeignKeyConstraint(["employee_id"], ["employee.id"]),
        sa.ForeignKeyConstraint(["yozgan_id"], ["user.id"]),
        sa.PrimaryKeyConstraint("id"),
    )
    op.create_index(
        "ix_messiz_stavka_kalit",
        "messiz_stavka",
        ["turi", "birlik", "amal_boshi"],
        unique=True,
        postgresql_where=sa.text("employee_id IS NULL AND NOT is_deleted"),
    )
    op.create_index(
        "ix_messiz_stavka_hodim",
        "messiz_stavka",
        ["turi", "birlik", "employee_id", "amal_boshi"],
        unique=True,
        postgresql_where=sa.text("employee_id IS NOT NULL AND NOT is_deleted"),
    )

    op.create_table(
        "messiz_tolov",
        sa.Column("kassa_order_id", sa.Integer(), nullable=False),
        sa.Column("messiz_ish_id", sa.Integer(), nullable=False),
        *_base(),
        sa.ForeignKeyConstraint(["kassa_order_id"], ["kassa_order.id"]),
        sa.ForeignKeyConstraint(["messiz_ish_id"], ["messiz_ish.id"]),
        sa.PrimaryKeyConstraint("id"),
        sa.UniqueConstraint("kassa_order_id"),
    )
    op.create_index("ix_messiz_tolov_messiz_ish_id", "messiz_tolov", ["messiz_ish_id"])

    op.create_table(
        "kdt_haqsiz_skan",
        sa.Column("scan_id", sa.Integer(), nullable=False),
        sa.Column("machine_id", sa.Integer(), nullable=False),
        sa.Column("yozuv_id", sa.String(length=32), nullable=False),
        sa.Column("kesilgan_at", sa.DateTime(timezone=True), nullable=False),
        *_base(),
        sa.ForeignKeyConstraint(["scan_id"], ["scan.id"]),
        sa.ForeignKeyConstraint(["machine_id"], ["machine.id"]),
        sa.PrimaryKeyConstraint("id"),
        sa.UniqueConstraint("scan_id"),
    )

    op.create_table(
        "ish_haqi_ushlanma",
        sa.Column("vedomost_id", sa.Integer(), nullable=False),
        sa.Column("employee_id", sa.Integer(), nullable=False),
        sa.Column("sabab", sa.String(length=20), nullable=False),
        sa.Column("messiz_ish_id", sa.Integer(), nullable=True),
        sa.Column("summa", sa.Numeric(precision=16, scale=2), nullable=False),
        *_base(),
        sa.ForeignKeyConstraint(["vedomost_id"], ["ish_haqi_vedomost.id"], ondelete="CASCADE"),
        sa.ForeignKeyConstraint(["employee_id"], ["employee.id"]),
        sa.ForeignKeyConstraint(["messiz_ish_id"], ["messiz_ish.id"]),
        sa.PrimaryKeyConstraint("id"),
    )
    op.create_index("ix_ish_haqi_ushlanma_vedomost_id", "ish_haqi_ushlanma", ["vedomost_id"])
    op.create_index("ix_ish_haqi_ushlanma_messiz_ish_id", "ish_haqi_ushlanma", ["messiz_ish_id"])
    op.create_index(
        "ux_ish_haqi_ushlanma_messiz",
        "ish_haqi_ushlanma",
        ["vedomost_id", "messiz_ish_id"],
        unique=True,
        postgresql_where=sa.text("messiz_ish_id IS NOT NULL"),
    )


def downgrade() -> None:
    op.drop_index("ux_ish_haqi_ushlanma_messiz", table_name="ish_haqi_ushlanma")
    op.drop_index("ix_ish_haqi_ushlanma_messiz_ish_id", table_name="ish_haqi_ushlanma")
    op.drop_index("ix_ish_haqi_ushlanma_vedomost_id", table_name="ish_haqi_ushlanma")
    op.drop_table("ish_haqi_ushlanma")
    op.drop_table("kdt_haqsiz_skan")
    op.drop_index("ix_messiz_tolov_messiz_ish_id", table_name="messiz_tolov")
    op.drop_table("messiz_tolov")
    op.drop_index("ix_messiz_stavka_hodim", table_name="messiz_stavka")
    op.drop_index("ix_messiz_stavka_kalit", table_name="messiz_stavka")
    op.drop_table("messiz_stavka")
    op.drop_index("ix_messiz_ish_hodim", table_name="messiz_ish")
    op.drop_index("ix_messiz_ish_ochiq", table_name="messiz_ish")
    op.drop_table("messiz_ish")
    op.drop_table("kdt_zanjir")
    op.drop_index("ix_kdt_ish_yozuv_chek", table_name="kdt_ish_yozuv")
    op.drop_index("ix_kdt_ish_yozuv_belgilash", table_name="kdt_ish_yozuv")
    op.drop_index("ix_kdt_ish_yozuv_vaqt", table_name="kdt_ish_yozuv")
    op.drop_index("ix_kdt_ish_yozuv_seq", table_name="kdt_ish_yozuv")
    op.drop_index("ux_kdt_ish_yozuv", table_name="kdt_ish_yozuv")
    op.drop_table("kdt_ish_yozuv")
