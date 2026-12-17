import { useState } from "react";
import { Alert, Button, Chip, LinearProgress, Typography } from "@mui/material";
import { ErrorState } from "../../../shared/components/states";
import { useOwnerFeatures } from "./capacityApi";
import { formatMoney, todayIsoDate } from "../types";
import {
  type Props,
  Feedback,
  Form,
  Field,
  Select,
  Target,
} from "./CapacityForms";
import { useData, useAction, names, integer, instant } from "./capacityApi";

export function Prices({ id }: Props) {
  const [preview, show] = useState("");
  const save = useAction(id);
  const query = useData<
    {
      id: string;
      priority: number;
      leadTimeMax: number;
      leadTimeMin: number;
      serviceId?: string;
      employeeId?: string;
      dayOfWeek?: number;
      timeFrom?: string;
      timeTo?: string;
      maxUses?: number;
      uses: number;
      discountType: string;
      discountValue: number;
      isActive: boolean;
    }[]
  >(id, "pricing/rules");
  const quote = useData<{
    servicePrice: number;
    discountAmount: number;
    finalPrice: number;
    currency: string;
  }>(id, preview, !!preview);
  if (query.error) return <ErrorState error={query.error} />;
  return (
    <>
      <Form
        busy={save.isPending}
        label="Kural ekle"
        submit={(f) =>
          save.mutate({
            url: "pricing/rules",
            body: {
              serviceId: f.get("serviceId") || null,
              employeeId: f.get("employeeId") || null,
              leadTimeMax: integer(f, "lead"),
              leadTimeMin: integer(f, "minLead"),
              timeFrom: f.get("timeFrom") ? f.get("timeFrom") + ":00" : null,
              timeTo: f.get("timeTo") ? f.get("timeTo") + ":00" : null,
              maxUses: f.get("maxUses") ? integer(f, "maxUses") : null,
              dayOfWeek: f.get("dow") ? integer(f, "dow") : null,
              priority: integer(f, "priority"),
              discountValue: integer(f, "value"),
              discountType: f.get("type"),
              isActive: true,
            },
          })
        }
      >
        <Target id={id} optional />
        <Target id={id} staff optional />
        <Select
          name="dow"
          label="Gün"
          optional
          items={names({
            "1": "Pazartesi",
            "2": "Salı",
            "3": "Çarşamba",
            "4": "Perşembe",
            "5": "Cuma",
            "6": "Cumartesi",
            "0": "Pazar",
          })}
        />
        <Field type="time" name="timeFrom" label="Başlangıç" optional />
        <Field type="time" name="timeTo" label="Bitiş" optional />
        <Field type="number" name="maxUses" label="Kullanım sınırı" optional />
        <Field
          type="number"
          name="minLead"
          label="En az kaç dk önce"
          value={0}
        />
        <Field
          name="lead"
          label="En çok kaç dk önce"
          type="number"
          value={180}
        />
        <Select
          name="type"
          label="İndirim türü"
          items={names({ Percent: "Yüzde", Fixed: "Sabit tutar" })}
        />
        <Field name="value" label="İndirim" type="number" value={20} />
        <Field name="priority" label="Öncelik" type="number" value={1} />
      </Form>
      <Feedback action={save} />
      {query.data?.map((r) => (
        <div key={r.id}>
          Öncelik {r.priority} · Son {r.leadTimeMax} dk ·{" "}
          {r.discountType === "Percent" ? "%" : ""}
          {r.discountValue} · {r.uses} / {r.maxUses ?? "∞"} kullanım
          {r.isActive &&
            query.data.some(
              (t) =>
                t.id !== r.id &&
                t.isActive &&
                (!r.serviceId || !t.serviceId || r.serviceId === t.serviceId) &&
                (!r.employeeId ||
                  !t.employeeId ||
                  r.employeeId === t.employeeId) &&
                (r.dayOfWeek == null ||
                  t.dayOfWeek == null ||
                  r.dayOfWeek === t.dayOfWeek) &&
                (r.timeFrom ?? "00:00") < (t.timeTo ?? "24:00") &&
                (t.timeFrom ?? "00:00") < (r.timeTo ?? "24:00") &&
                (r.leadTimeMin ?? 0) <= (t.leadTimeMax ?? Infinity) &&
                (t.leadTimeMin ?? 0) <= (r.leadTimeMax ?? Infinity),
            ) && (
              <Chip
                label="Kuralın kapsamı başka bir kuralla çakışıyor"
                color="warning"
              />
            )}
          <Button
            disabled={save.isPending}
            onClick={() =>
              save.mutate({
                url: "pricing/rules/" + r.id,
                method: "PUT",
                body: { ...r, isActive: !r.isActive },
              })
            }
          >
            {r.isActive ? "Kapat" : "Aç"}
          </Button>
          <Button
            disabled={save.isPending}
            onClick={() => {
              if (confirm("Kural kaldırılsın mı?"))
                save.mutate({ url: "pricing/rules/" + r.id, method: "DELETE" });
            }}
          >
            Kaldır
          </Button>
        </div>
      ))}
      <Form
        label="Önizleme"
        submit={(f) =>
          show(
            "pricing/quote?serviceId=" +
              f.get("serviceId") +
              "&employeeId=" +
              f.get("employeeId") +
              "&date=" +
              instant(f),
          )
        }
      >
        <Target id={id} />
        <Target id={id} staff />
        <Field name="date" type="datetime-local" label="Randevu tarihi" />
      </Form>
      {quote.error && <ErrorState error={quote.error} />}
      {quote.data && (
        <Alert severity="info">
          {quote.data.servicePrice == null
            ? "Fiyat tanımlanmamış"
            : quote.data.servicePrice +
              " − " +
              quote.data.discountAmount +
              " = " +
              formatMoney(quote.data.finalPrice, quote.data.currency)}
        </Alert>
      )}
    </>
  );
}

function FinancialSummary({ id, query }: Props & { query: string }) {
  const features = useOwnerFeatures(id);
  const enabled = ["CASH_MANAGEMENT", "COMMISSION_MANAGEMENT"].every((code) =>
    features.data?.some((x) => x.code === code && x.isEnabled),
  );
  const data = useData<
    {
      serviceId: string;
      currency: string;
      revenue: number;
      refunds: number;
      commission: number;
      afterCommission: number;
    }[]
  >(id, "reports/margins?" + query, enabled);
  if (!enabled) return null;
  if (data.error) return <ErrorState error={data.error} />;
  return (
    <>
      {data.data?.map((x) => (
        <Typography key={x.serviceId + x.currency}>
          Hizmet {x.serviceId.slice(0, 8)} · İade{" "}
          {formatMoney(x.refunds, x.currency)} · Prim{" "}
          {formatMoney(x.commission, x.currency)} · Komisyon sonrası gelir{" "}
          {formatMoney(x.afterCommission, x.currency)}
        </Typography>
      ))}
    </>
  );
}

type Report = {
  items: {
    key: string;
    count: number;
    occupancy: number;
    freeMinutes: number;
    noShow: number;
    cancelled: number;
    confirmed: number;
    revPash: number;
    revenue: number;
  }[];
  occupancy: number;
  noShow: number;
  waitlistRecovered: number;
  recoveredRevenue: number;
  customers?: {
    new: number;
    returning: number;
    guestVisits: number;
    reminded: number;
    missedWithReminder: number;
    withoutReminder: number;
    missedWithoutReminder: number;
  };
  discounts?: {
    ruleId: string;
    visits: number;
    revenue: number;
    savings: number;
  }[];
};
export function Analytics({
  id,
  compact = false,
}: Props & { compact?: boolean }) {
  const [url, set] = useState("reports/occupancy");
  const query = useData<Report>(id, url);
  const r = query.data;
  const rows =
    r?.items.map((x) => [
      x.key,
      x.count,
      x.occupancy,
      x.freeMinutes,
      x.noShow,
      x.cancelled,
      x.confirmed,
      x.revenue,
      x.revPash,
    ]) ?? [];
  const headers = [
    "Dönem",
    "Adet",
    "Doluluk %",
    "Boş dk",
    "Gelmedi %",
    "İptal %",
    "Teyit %",
    "Gelir",
    "RevPASH",
  ];
  const csv = [headers, ...rows].map((row) => row.join(";")).join("\r\n");
  return (
    <>
      {!compact && (
        <Form
          label="Raporla"
          submit={(f) =>
            set(
              "reports/" +
                (f.get("by") === "heatmap" ? "heatmap" : "occupancy") +
                "?groupBy=" +
                (f.get("by") === "heatmap" ? "hour" : f.get("by")) +
                "&from=" +
                f.get("from") +
                "&to=" +
                f.get("to"),
            )
          }
        >
          <Field name="from" type="date" label="Başlangıç" />
          <Field name="to" type="date" label="Bitiş" value={todayIsoDate()} />
          <Select
            name="by"
            label="Grupla"
            items={names({
              day: "Gün",
              hour: "Saat",
              employee: "Çalışan",
              service: "Hizmet",
              heatmap: "Gün ve saat",
            })}
          />
        </Form>
      )}
      {query.error && <ErrorState error={query.error} />}
      {r && (
        <Typography variant="h6">
          Doluluk %{r.occupancy} · Gelmedi %{r.noShow} · {r.waitlistRecovered}{" "}
          bekleme listesi kazanımı · {r.recoveredRevenue ?? 0} gelir
        </Typography>
      )}
      {!compact && r && (
        <>
          {r.customers && (
            <>
              <Typography>
                Yeni müşteri {r.customers.new} · Geri dönen{" "}
                {r.customers.returning} · Misafir ziyareti{" "}
                {r.customers.guestVisits}
              </Typography>
              <Typography>
                Gelmeyenler · Hatırlatma teslim edilmiş{" "}
                {r.customers.missedWithReminder}/{r.customers.reminded} ·
                Teslimat kaydı bulunmayan {r.customers.missedWithoutReminder}/
                {r.customers.withoutReminder}
              </Typography>
            </>
          )}
          {r.discounts?.map((d) => (
            <Typography key={d.ruleId}>
              Kural {d.ruleId.slice(0, 8)} · {d.visits} ziyaret · {d.savings}{" "}
              indirim · {d.revenue} gelir
            </Typography>
          ))}
          <FinancialSummary id={id} query={url.split("?")[1] ?? ""} />
          <Button
            download="kapasite.csv"
            href={
              "data:text/csv;charset=utf-8," +
              encodeURIComponent("\uFEFF" + csv)
            }
          >
            CSV indir
          </Button>
          <div style={{ overflowX: "auto" }}>
            <table style={{ width: "100%" }}>
              <thead>
                <tr>
                  {headers.map((h) => (
                    <th key={h}>{h}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row[0]}>
                    {row.map((c, i) => (
                      <td key={i} style={{ padding: 6 }}>
                        {c}
                        {i === 2 && (
                          <LinearProgress
                            variant="determinate"
                            value={Math.min(100, Number(c))}
                          />
                        )}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </>
  );
}
