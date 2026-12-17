import { useState } from "react";
import {
  Alert,
  Button,
  Card,
  CardContent,
  Stack,
  Typography,
} from "@mui/material";
import {
  ErrorState,
  LoadingState,
  EmptyState,
} from "../../../shared/components/states";
import { useOwnerFeatures } from "./capacityApi";
import { type Props, Feedback } from "./CapacityForms";
import { useData, useAction } from "./capacityApi";
import { formatDateTime, formatMoney } from "../types";

type Gap = {
  employeeId: string;
  employee: string;
  serviceId: string;
  service: string;
  start: string;
  end: string;
  price?: number;
  currency: string;
  candidates: number;
};
type Day = {
  pending: number;
  dormant: number;
  freeMinutes: number;
  potential: { currency: string; amount: number }[];
  options: Gap[];
};

export function Openings({ id, go }: Props & { go: (label: string) => void }) {
  const [offset, select] = useState(0);
  const query = useData<Day>(id, "reports/openings?offset=" + offset);
  const totals = useData<{
    occupancy: number;
    noShow: number;
    waitlistRecovered: number;
  }>(id, "reports/occupancy");
  const features = useOwnerFeatures(id);
  const save = useAction(id);
  const enabled = (code: string) =>
    features.data?.some((f) => f.code === code && f.isEnabled);
  const day = query.data;
  if (query.error) return <ErrorState error={query.error} />;
  if (!day) return <LoadingState />;
  return (
    <>
      <Stack direction="row" spacing={1}>
        {["Bugün", "Yarın"].map((name, i) => (
          <Button
            key={name}
            variant={offset === i ? "contained" : "outlined"}
            onClick={() => select(i)}
          >
            {name}
          </Button>
        ))}
      </Stack>
      <Stack direction="row" sx={{ flexWrap: "wrap", gap: 2 }}>
        <Card variant="outlined">
          <CardContent>
            Hizmete uygun boş süre
            <Typography variant="h5">{day.freeMinutes} dk</Typography>
          </CardContent>
        </Card>
        <Card variant="outlined">
          <CardContent>
            Olası gelir
            <Typography variant="h5">
              {day.potential
                .map((x) => formatMoney(x.amount, x.currency))
                .join(" · ") || "—"}
            </Typography>
          </CardContent>
        </Card>
        <Card variant="outlined">
          <CardContent>
            Teyit bekleyen<Typography variant="h5">{day.pending}</Typography>
          </CardContent>
        </Card>
      </Stack>
      <Typography variant="caption">
        Tahmin, personel başına çakışmayan hizmet seçeneklerinin fiyat
        toplamıdır. Ortak oda ve ekipmanlar nedeniyle tamamı aynı anda
        satılamayabilir.
      </Typography>
      {totals.data && (
        <Typography>
          Son 30 gün · %{totals.data.occupancy} doluluk · %{totals.data.noShow}{" "}
          gelmeme · {totals.data.waitlistRecovered} kabul edilen teklif
        </Typography>
      )}
      {!!day.pending && (
        <Alert
          severity="warning"
          action={
            <Button onClick={() => go("Teyit ve mesajlar")}>Ayarlar</Button>
          }
        >
          Teyit bekleyen randevular için hatırlatma ayarlarını kontrol edin.
        </Alert>
      )}
      {!!day.dormant && (
        <Alert
          severity="info"
          action={
            <Button onClick={() => go("Seriler")}>Önerileri düzenle</Button>
          }
        >
          Son 60 gündür gelmeyen {day.dormant} kayıtlı müşteri var. Geri kazanım
          için iletişim izinlerini kontrol edin.
        </Alert>
      )}
      <Feedback action={save} />
      {!day.options.length && (
        <EmptyState label="Bu gün için uygun boşluk bulunmadı." />
      )}
      {day.options.map((x) => (
        <Card variant="outlined" key={x.employeeId + x.start}>
          <CardContent>
            <Typography variant="subtitle1">
              {formatDateTime(x.start)} · {x.service} · {x.employee}
            </Typography>
            <Typography variant="body2">
              {Math.round((Date.parse(x.end) - Date.parse(x.start)) / 60000)} dk
              ·{" "}
              {x.price == null
                ? "Fiyat tanımsız"
                : formatMoney(x.price, x.currency)}{" "}
              · {x.candidates} uygun aday
            </Typography>
            {x.candidates > 0 && (
              <Button onClick={() => go("Bekleme listesi")}>
                Bekleme listesini incele
              </Button>
            )}
            {enabled("DYNAMIC_PRICING") && x.price != null && (
              <Button
                disabled={save.isPending}
                onClick={() => {
                  if (
                    confirm(
                      formatDateTime(x.start) +
                        " saatindeki " +
                        x.service +
                        " hizmetine %10 indirim uygulansın mı?",
                    )
                  )
                    save.mutate({
                      url: "pricing/rules",
                      body: {
                        employeeId: x.employeeId,
                        serviceId: x.serviceId,
                        validFrom: x.start,
                        validTo: new Date(
                          Date.parse(x.start) + 60000,
                        ).toISOString(),
                        leadTimeMin: 0,
                        discountValue: 10,
                        discountType: "Percent",
                        priority: 100,
                        isActive: true,
                        maxUses: 1,
                      },
                    });
                }}
              >
                Bu saate %10 indirim tanımla
              </Button>
            )}
          </CardContent>
        </Card>
      ))}
    </>
  );
}
