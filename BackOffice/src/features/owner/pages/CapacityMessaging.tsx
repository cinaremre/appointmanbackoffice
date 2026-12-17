import { useState } from "react";
import { Button, MenuItem, TextField, Typography } from "@mui/material";
import { ErrorState, LoadingState } from "../../../shared/components/states";
import { formatDateTime, formatMoney } from "../types";
import { type Props, Feedback, Form, Field, Check } from "./CapacityForms";
import { useData, useAction, names, integer } from "./capacityApi";

export function Messages({ id }: Props) {
  const save = useAction(id);
  const settings = useData<{
    smsEnabled: boolean;
    whatsAppEnabled: boolean;
    autoCancelUnconfirmed: boolean;
    freeChannelsFirst: boolean;
    smsSpendLimit?: number;
    whatsAppSpendLimit?: number;
  }>(id, "messaging/settings");
  const logs = useData<
    {
      template: string;
      channel: string;
      status: string;
      createdAt: string;
      attempts: number;
      cost: number;
      error?: string;
    }[]
  >(id, "messaging/logs");
  const templates = useData<{
    defaults: Record<string, string>;
    items: { channel: string; name: string; text: string }[];
  }>(id, "messaging/templates");
  const [channel, select] = useState("Sms");
  const [name, set] = useState("Reminder");
  const error = settings.error || logs.error || templates.error;
  const s = settings.data;
  if (error) return <ErrorState error={error} />;
  if (!s || !templates.data) return <LoadingState />;
  const current = templates.data.items.find(
    (t) => t.channel === channel && t.name === name,
  );
  return (
    <>
      <Form
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url: "messaging/settings",
            method: "PUT",
            body: {
              smsEnabled: f.has("sms"),
              whatsAppEnabled: f.has("wa"),
              autoCancelUnconfirmed: f.has("cancel"),
              freeChannelsFirst: f.has("free"),
              smsSpendLimit: f.get("smsLimit") ? integer(f, "smsLimit") : null,
              whatsAppSpendLimit: f.get("waLimit")
                ? integer(f, "waLimit")
                : null,
            },
          })
        }
      >
        <Check
          name="free"
          label="Önce ücretsiz kanalları kullan"
          on={s.freeChannelsFirst}
        />
        <Field
          name="smsLimit"
          label="SMS aylık limit (TL)"
          type="number"
          value={s.smsSpendLimit}
          optional
        />
        <Field
          name="waLimit"
          label="WhatsApp aylık limit (TL)"
          type="number"
          value={s.whatsAppSpendLimit}
          optional
        />
        <Check name="sms" label="SMS" on={s.smsEnabled} />
        <Check name="wa" label="WhatsApp" on={s.whatsAppEnabled} />
        <Check
          name="cancel"
          label="Teyit isteğinin tesliminden 24 saat sonra hâlâ bekleyen randevuları son 24 saatte iptal et"
          on={s.autoCancelUnconfirmed}
        />
      </Form>
      <Typography variant="h6">Şablonlar</Typography>
      <Form
        busy={save.isPending}
        submit={(f) =>
          save.mutate({
            url: "messaging/templates",
            body: { channel, name, text: f.get("message") },
          })
        }
      >
        <TextField
          select
          value={channel}
          onChange={(e) => select(e.target.value)}
        >
          <MenuItem value="Sms">SMS</MenuItem>
          <MenuItem value="WhatsApp">WhatsApp</MenuItem>
        </TextField>
        <TextField select value={name} onChange={(e) => set(e.target.value)}>
          {names({
            Reminder: "Hatırlatma",
            ConfirmationRequest: "Teyit isteği",
            Confirmed: "Onay",
            Cancelled: "İptal",
            Rescheduled: "Erteleme",
            NoShowFollowUp: "Gelmeyen müşteri",
            ReviewRequest: "Yorum isteği",
          }).map((n) => (
            <MenuItem value={n.id} key={n.id}>
              {n.name}
            </MenuItem>
          ))}
        </TextField>
        <TextField
          key={channel + name}
          multiline
          fullWidth
          required
          label="İçerik"
          name="message"
          defaultValue={current?.text ?? templates.data.defaults[name]}
        />
        <Button
          disabled={save.isPending}
          onClick={() =>
            save.mutate({ url: "messaging/test-send", body: { channel } })
          }
        >
          Kendime test gönder
        </Button>
      </Form>
      <Feedback action={save} />
      <Typography variant="h6">Son gönderimler</Typography>
      {logs.data?.map((l, i) => (
        <div key={i}>
          {formatDateTime(l.createdAt)} · {l.channel} · {l.template} ·{" "}
          {(
            {
              Delivered: "Teslim edildi",
              Failed: "Başarısız",
              Queued: "Sırada",
              Retry: "Tekrar denenecek",
              Accepted: "Sağlayıcı kabul etti",
              Unknown: "Sonuç belirsiz",
              Skipped: "Atlandı",
              Sending: "Gönderiliyor",
            } as Record<string, string>
          )[l.status] ?? l.status}{" "}
          · {l.attempts} deneme · {formatMoney(l.cost ?? 0, "TRY")} {l.error}
        </div>
      ))}
    </>
  );
}
