import { useState } from "react";
import { Alert, Button, Chip, TextField, Typography } from "@mui/material";
import { ErrorState, LoadingState } from "../../../shared/components/states";
import { formatDateTime } from "../types";
import { type Props, Feedback, Form, Field, Check } from "./CapacityForms";
import { useData, useAction, integer } from "./capacityApi";

type Score = {
  reliability: {
    score: number;
    noShows: number;
    lateCancellations: number;
    completed: number;
  };
  thresholdReached: boolean;
};
export function Risk({
  id,
  customer,
  phone,
}: Props & { customer?: string; phone?: string }) {
  const data = useData<Score>(
    id,
    customer
      ? "customers/" + customer + "/reliability"
      : "customers/lookup?phone=" + encodeURIComponent(phone ?? ""),
    !!customer || !!phone,
  );
  if (data.error) return <ErrorState error={data.error} />;
  const r = data.data?.reliability;
  return r ? (
    <Chip
      color={
        r.score < 50 || data.data?.thresholdReached ? "warning" : "default"
      }
      label={"Güvenilirlik " + r.score + "/100 · " + r.noShows + " gelmedi"}
      title={r.completed + " tamamlandı, " + r.lateCancellations + " geç iptal"}
    />
  ) : null;
}
export function Policy({ id }: Props) {
  const rows = useData<
    { id: string; userId: string; reason: string; blacklistedAt: string }[]
  >(id, "policy/blacklist");
  const save = useAction(id);
  return (
    <>
      <PolicyForm id={id} />
      <Typography variant="h6">Kara liste incelemesi</Typography>
      {rows.error && <ErrorState error={rows.error} />}
      {rows.data?.map((x) => (
        <Form
          key={x.id}
          label="Engeli kaldır"
          submit={(f) =>
            save.mutate({
              url: "policy/blacklist/" + x.id + "/remove",
              body: { text: f.get("reason") },
            })
          }
        >
          <Typography>
            {x.userId} · {x.reason} · {formatDateTime(x.blacklistedAt)}
          </Typography>
          <Field name="reason" label="Gerekçe" />
        </Form>
      ))}
      <Feedback action={save} />
    </>
  );
}
function PolicyForm({ id }: Props) {
  const url = "businesses/" + id + "/appointment-policy";
  const query = useData<{
    text: string;
    noShowThreshold: number;
    autoBlacklist: boolean;
    draftSaleOnCompletion: boolean;
  }>(id, url);
  const [phone, lookup] = useState("");
  const save = useAction(id);
  const p = query.data;
  if (query.error) return <ErrorState error={query.error} />;
  if (!p) return <LoadingState />;
  return (
    <>
      <Typography variant="h6">Randevu politikası</Typography>
      <Form
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url,
            method: "PUT",
            body: {
              text: f.get("text"),
              noShowThreshold: integer(f, "limit") || null,
              autoBlacklist: f.has("block"),
              draftSaleOnCompletion: f.has("draft"),
            },
          })
        }
      >
        <TextField
          fullWidth
          multiline
          name="text"
          label="Müşteriye gösterilecek bilgi"
          defaultValue={p.text ?? ""}
        />
        <Field
          label="Gelmeme eşiği"
          name="limit"
          type="number"
          value={p.noShowThreshold}
          optional
        />
        <Check
          name="block"
          label="Eşikte kara listeye al"
          on={p.autoBlacklist}
        />
        <Check
          name="draft"
          label="Tamamlandığında taslak satış oluştur"
          on={p.draftSaleOnCompletion}
        />
      </Form>
      <Feedback action={save} />
      <Typography variant="h6">Misafir geçmişi</Typography>
      <Form label="Sorgula" submit={(f) => lookup(String(f.get("phone")))}>
        <Field name="phone" label="Telefon" type="tel" />
      </Form>
      {phone && <Risk id={id} phone={phone} />}
    </>
  );
}

export function ReviewResponse({ id, review }: Props & { review: string }) {
  const url = "reviews/" + review + "/reply";
  const query = useData<{ text: string }>(id, url);
  const save = useAction(id);
  const text = query.data?.text;
  if (query.error) return <ErrorState error={query.error} />;
  return (
    <>
      {text}
      <Button
        disabled={save.isPending || !query.data}
        onClick={() => {
          const value = prompt("İşletme yanıtı", text ?? "");
          if (value?.trim())
            save.mutate({
              url,
              method: text ? "PUT" : "POST",
              body: { text: value },
            });
        }}
      >
        {text ? "Düzenle" : "Yanıtla"}
      </Button>
      {text && (
        <Button
          onClick={() => {
            if (confirm("Yanıt kaldırılsın mı?"))
              save.mutate({ url, method: "DELETE" });
          }}
        >
          Kaldır
        </Button>
      )}
      <Feedback action={save} />
    </>
  );
}

export function CreateSale({
  id,
  appointment,
}: Props & { appointment: string }) {
  const save = useAction(id);
  return (
    <>
      <Button
        disabled={save.isPending || save.isSuccess}
        onClick={() =>
          save.mutate({ url: "appointments/" + appointment + "/draft-sale" })
        }
      >
        Taslak satış oluştur
      </Button>
      <Feedback action={save} />
    </>
  );
}

export function Referrals({ id }: Props) {
  const save = useAction(id);
  const query = useData<
    { id: string; code: string; reward: string; createdAt: string }[]
  >(id, "referrals");
  if (query.error) return <ErrorState error={query.error} />;
  return (
    <>
      <Alert severity="info">
        Davet kaydı ödülü otomatik uygulamaz. İki müşteri de bu işletmeden
        randevu almış olmalıdır.
      </Alert>
      <Form
        busy={save.isPending}
        label="Davet kaydet"
        submit={(f) =>
          save.mutate({ url: "referrals", body: Object.fromEntries(f) })
        }
      >
        <Field name="code" label="Davet kodu" />
        <Field name="inviterId" label="Davet eden müşteri ID" />
        <Field name="inviteeId" label="Davet edilen müşteri ID" />
        <Field name="reward" label="Ödül tanımı" />
      </Form>
      <Feedback action={save} />
      {query.data?.map((r) => (
        <div key={r.id}>
          {formatDateTime(r.createdAt)} · {r.code} · {r.reward}
        </div>
      ))}
    </>
  );
}
