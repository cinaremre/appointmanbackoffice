import { useState } from "react";
import {
  Alert,
  Button,
  Chip,
  MenuItem,
  TextField,
  Typography,
} from "@mui/material";
import {
  ErrorState,
  LoadingState,
  EmptyState,
} from "../../../shared/components/states";
import { formatDateTime, todayIsoDate } from "../types";
import {
  type Props,
  type Named,
  Feedback,
  Form,
  Field,
  Select,
  Target,
  Check,
} from "./CapacityForms";
import { useData, useAction, names, integer, instant } from "./capacityApi";

export function Waitlist({ id }: Props) {
  const save = useAction(id);
  const settings = useData<{
    autoOffer: boolean;
    priorityRule: string;
    maxCandidates: number;
    offerTtlMinutes: number;
  }>(id, "waitlist/settings");
  const entries = useData<
    {
      id: string;
      earliestDate: string;
      status: number;
      preferredTimeRange: string;
    }[]
  >(id, "waitlist/entries");
  const offers = useData<
    { id: string; waitlistEntryId: string; status: number; slotStart: string }[]
  >(id, "waitlist/offers");
  const s = settings.data;
  const error = settings.error || entries.error || offers.error;
  if (error) return <ErrorState error={error} />;
  if (!s) return <LoadingState />;
  return (
    <>
      <Form
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url: "waitlist/settings",
            method: "PUT",
            body: {
              autoOffer: f.has("auto"),
              maxCandidates: integer(f, "max"),
              offerTtlMinutes: integer(f, "ttl"),
              priorityRule: String(f.get("priority") || "FIFO"),
            },
          })
        }
      >
        <Check name="auto" label="Sırayla otomatik teklif" on={s.autoOffer} />
        <TextField
          select
          size="small"
          name="priority"
          label="Teklif önceliği"
          defaultValue={s.priorityRule ?? "FIFO"}
        >
          <MenuItem value="FIFO">Başvuru sırası</MenuItem>
          <MenuItem value="Recent">En son hizmet alan</MenuItem>
          <MenuItem value="Package">Aktif paket sahibi</MenuItem>
          <MenuItem value="Reliability">Güvenilirlik puanı</MenuItem>
        </TextField>
        <Field
          name="max"
          label="En fazla aday"
          type="number"
          value={s.maxCandidates}
        />
        <Field
          name="ttl"
          label="Teklif süresi (dk)"
          type="number"
          value={s.offerTtlMinutes}
        />
      </Form>
      <Feedback action={save} />
      <Typography variant="h6">
        {offers.data?.filter((x) => x.status === 1).length ?? 0} teklif kabul
        edildi
      </Typography>
      {!entries.data?.length && <EmptyState label="Bekleme listesi boş." />}
      {entries.data?.map((x, i) => (
        <div key={x.id}>
          {i + 1}. {formatDateTime(x.earliestDate)} · {x.preferredTimeRange} ·{" "}
          {["Bekliyor", "Karşılandı", "İptal", "Süresi doldu"][x.status]}
          {offers.data
            ?.filter((o) => o.waitlistEntryId === x.id)
            .map((o) => (
              <Chip
                key={o.id}
                label={
                  formatDateTime(o.slotStart) +
                  " · " +
                  ["Yanıt bekliyor", "Kabul", "Ret", "Süre doldu", "Geçersiz"][
                    o.status
                  ]
                }
              />
            ))}
        </div>
      ))}
    </>
  );
}

export function Groups({ id }: Props) {
  const save = useAction(id);
  return (
    <>
      <Form
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url: "services/" + f.get("serviceId") + "/group-capacity",
            method: "PUT",
            body: integer(f, "size"),
          })
        }
      >
        <Target id={id} />
        <Field name="size" type="number" label="Kişi kapasitesi" value={1} />
      </Form>
      <Feedback action={save} />
    </>
  );
}

export function Queue({ id }: Props) {
  const save = useAction(id);
  const query = useData<{
    averageMinutes: number;
    suggestions?: {
      entryId: string;
      employeeId: string;
      employee: string;
      startsAt: string;
      minutes: number;
    }[];
    items: { id: string; name: string; status: string; joinedAt: string }[];
  }>(id, "walkin/queue");
  if (query.error) return <ErrorState error={query.error} />;
  return (
    <>
      <Typography variant="h6">
        Ortalama bekleme {query.data?.averageMinutes ?? 0} dk
      </Typography>
      <Form
        busy={save.isPending}
        label="Sıraya al"
        submit={(f) =>
          save.mutate({
            url: "walkin/entries",
            body: {
              name: f.get("name"),
              phone: f.get("phone") || null,
              serviceId: f.get("serviceId") || null,
              employeeId: f.get("employeeId") || null,
            },
          })
        }
      >
        <Field name="name" label="Ad soyad" />
        <Field name="phone" label="Telefon" optional />
        <Target id={id} optional />
        <Target id={id} staff optional />
      </Form>
      <Feedback action={save} />
      {query.data?.items.map((x) => (
        <div key={x.id}>
          {formatDateTime(x.joinedAt)} · {x.name} ·{" "}
          {
            (
              {
                Waiting: "Bekliyor",
                Called: "Çağrıldı",
                Completed: "Tamamlandı",
                Cancelled: "İptal",
              } as Record<string, string>
            )[x.status]
          }
          {query.data?.suggestions
            ?.filter((y) => y.entryId === x.id)
            .sort((a, b) => a.minutes - b.minutes)
            .slice(0, 3)
            .map((y) => (
              <Button
                key={y.employeeId}
                disabled={save.isPending}
                onClick={() => {
                  if (
                    confirm(
                      y.employee +
                        " ile " +
                        formatDateTime(y.startsAt) +
                        " için randevu oluşturulsun mu?",
                    )
                  )
                    save.mutate({
                      url: "walkin/" + x.id + "/book",
                      body: { employeeId: y.employeeId, startsAt: y.startsAt },
                    });
                }}
              >
                {y.employee} · {y.minutes} dk sonra randevuya dönüştür
              </Button>
            ))}
          {["Waiting", "Called"].includes(x.status) &&
            [x.status === "Waiting" ? "call" : "complete", "cancel"].map(
              (a) => (
                <Button
                  key={a}
                  disabled={save.isPending}
                  onClick={() =>
                    save.mutate({ url: "walkin/" + x.id + "/" + a })
                  }
                >
                  {a === "call"
                    ? "Çağır"
                    : a === "complete"
                      ? "Tamamla"
                      : "İptal"}
                </Button>
              ),
            )}
        </div>
      ))}
    </>
  );
}

export function MoveSeriesForm({
  id,
  series,
  appointment,
}: Props & { series: string; appointment: string }) {
  const save = useAction(id);
  return (
    <details>
      <summary>Seriyi düzenle</summary>
      <Form
        label="Randevuyu taşı"
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            method: "PUT",
            url: "recurring-series/" + series,
            body: {
              appointmentId: appointment,
              startsAt: instant(f),
              following: f.has("following"),
            },
          })
        }
      >
        <Field type="datetime-local" name="date" label="Yeni saat" />
        <Check
          name="following"
          label="Sonrakileri aynı süre kadar kaydır"
          on={false}
        />
      </Form>
      <Feedback action={save} />
    </details>
  );
}
export function Series({ id }: Props) {
  const settings = useData<{ weeks: number | null; automatic: boolean }>(
    id,
    "recurring-series/settings",
  );
  const save = useAction(id);
  const query = useData<
    {
      id: string;
      startsAt: string;
      guestFirstName: string;
      occurrences: number;
      status: string;
    }[]
  >(id, "recurring-series");
  if (query.error) return <ErrorState error={query.error} />;
  return (
    <>
      {settings.error && <ErrorState error={settings.error} />}
      {settings.data && (
        <Form
          busy={save.isPending}
          label="Yeniden planlamayı kaydet"
          submit={(f) =>
            save.mutate({
              url: "recurring-series/settings",
              method: "PUT",
              body: {
                weeks: integer(f, "weeks") || null,
                automatic: f.has("auto"),
              },
            })
          }
        >
          <Field
            name="weeks"
            type="number"
            value={settings.data.weeks}
            label="Kaç hafta sonra? (1–12)"
            optional
          />
          <Check
            name="auto"
            label="Ayrı izin veren müşteriye otomatik randevu oluştur"
            on={settings.data.automatic}
          />
        </Form>
      )}
      <Typography variant="body2">
        Hafta alanını boş bırakmak önerileri durdurur. Otomatik işlem için
        müşterinin ayrıca izin vermesi gerekir.
      </Typography>
      <Form
        label="Seri oluştur"
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url: "recurring-series",
            body: {
              guestFirstName: f.get("first"),
              guestLastName: f.get("last"),
              guestPhoneNumber: f.get("phone"),
              serviceId: f.get("serviceId"),
              employeeId: f.get("employeeId"),
              frequency: f.get("frequency"),
              startsAt: instant(f),
              interval: 1,
              occurrences: integer(f, "count"),
            },
          })
        }
      >
        <Field name="first" label="Misafir adı" />
        <Field name="last" label="Soyadı" />
        <Field name="phone" label="Telefon" />
        <Target id={id} />
        <Target id={id} staff />
        <Field name="date" type="datetime-local" label="İlk randevu" />
        <Select
          name="frequency"
          label="Sıklık"
          items={names({
            Weekly: "Haftalık",
            BiWeekly: "İki haftada bir",
            Monthly: "Aylık",
          })}
        />
        <Field name="count" type="number" label="Tekrar (1–12)" value={4} />
      </Form>
      <Feedback action={save} />
      <Alert severity="info">
        Duraklatma mevcut randevuları korur. Seri iptali gelecekteki randevuları
        iptal eder.
      </Alert>
      {query.data?.map((s) => (
        <div key={s.id}>
          {formatDateTime(s.startsAt)} · {s.guestFirstName} · {s.occurrences}{" "}
          tekrar ·{" "}
          {s.status === "Active"
            ? "Aktif"
            : s.status === "Paused"
              ? "Duraklatıldı"
              : "İptal"}
          {s.status !== "Cancelled" &&
            [s.status === "Active" ? "pause" : "resume", "cancel"].map((a) => (
              <Button
                key={a}
                disabled={save.isPending}
                onClick={() => {
                  if (
                    a !== "cancel" ||
                    confirm("Gelecekteki seri randevuları iptal edilsin mi?")
                  )
                    save.mutate({ url: "recurring-series/" + s.id + "/" + a });
                }}
              >
                {a === "pause"
                  ? "Duraklat"
                  : a === "resume"
                    ? "Devam et"
                    : "İptal"}
              </Button>
            ))}
        </div>
      ))}
    </>
  );
}

export function Resources({ id }: Props) {
  const [date, set] = useState(todayIsoDate());
  const save = useAction(id);
  const query = useData<{
    resources: (Named & {
      capacity: number;
      type: string;
      isActive: boolean;
    })[];
    calendar: {
      resourceId: string;
      appointmentDate: string;
      endTime: string;
      quantity: number;
    }[];
  }>(id, "resources?date=" + date, !!date);
  if (query.error) return <ErrorState error={query.error} />;
  return (
    <>
      <Form
        label="Kaynak ekle"
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url: "resources",
            body: {
              name: f.get("name"),
              type: f.get("type"),
              capacity: integer(f, "size"),
              serviceId: f.get("serviceId"),
              quantity: integer(f, "qty"),
              isActive: true,
            },
          })
        }
      >
        <Field name="name" label="Kaynak adı" />
        <Select
          name="type"
          label="Tür"
          items={names({ Room: "Oda", Chair: "Koltuk", Equipment: "Ekipman" })}
        />
        <Field name="size" label="Kapasite" type="number" value={1} />
        <Target id={id} />
        <Field name="qty" label="Kişi başına" type="number" value={1} />
      </Form>
      <Feedback action={save} />
      <TextField
        label="Günlük kaynak takvimi"
        type="date"
        value={date}
        onChange={(e) => set(e.target.value)}
      />
      {query.data?.resources.map((r) => (
        <div key={r.id}>
          <strong>
            {r.name} · {r.capacity} birim
          </strong>
          <Button
            disabled={save.isPending}
            onClick={() =>
              save.mutate({
                url: "resources/" + r.id,
                method: "PUT",
                body: { ...r, isActive: !r.isActive, quantity: 1 },
              })
            }
          >
            {r.isActive ? "Devre dışı bırak" : "Etkinleştir"}
          </Button>
          <Button
            disabled={save.isPending}
            onClick={() => {
              if (confirm("Kaynak ve hizmet bağlantıları kaldırılsın mı?"))
                save.mutate({ url: "resources/" + r.id, method: "DELETE" });
            }}
          >
            Kaldır
          </Button>
          {query.data.calendar
            .filter((x) => x.resourceId === r.id)
            .map((x, i) => (
              <div key={i}>
                {formatDateTime(x.appointmentDate)} –{" "}
                {formatDateTime(x.endTime)} · {x.quantity} birim
              </div>
            ))}
        </div>
      ))}
    </>
  );
}
