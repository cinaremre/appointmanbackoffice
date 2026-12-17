import { OwnerOffers } from "./OwnerOffers";
import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Alert,
  Button,
  Card,
  CardContent,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  LinearProgress,
  MenuItem,
  Stack,
  Switch,
  Tab,
  Tabs,
  TextField,
  Typography,
} from "@mui/material";
import {
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
} from "../../../shared/components/states";
import {
  ownerDeleteItem,
  ownerGetItem,
  ownerGetList,
  ownerPostItem,
  ownerPutItem,
  useOwnedBusinesses,
} from "../api/ownerClient";
import { formatMoney } from "../types";

type Price = {
  netAmount: number;
  vatAmount: number;
  grossAmount: number;
  currency: string;
};
type Product = {
  code: string;
  name: string;
  description: string;
  defaultQuota: number | null;
  unit: number;
  monthlyPrice?: Price;
  yearlyPrice?: Price;
  purchased: boolean;
  includedInPlan: boolean;
};
type AddOn = {
  nextQuantity?: number | null;
  id: string;
  featureName: string;
  featureCode: string;
  quantity: number;
  status: number;
  startsAt: string;
  endsAt: string;
  cancelAtPeriodEnd: boolean;
  totalGrossAmount: number;
  currency: string;
};
type Subscription = {
  billingPeriod: number;
  addOns: AddOn[];
  totalGrossAmount: number;
  currency: string;
};
type Invoice = Price & {
  id: string;
  periodStart: string;
  periodEnd: string;
  isRefund: boolean;
  lines: (Price & { description: string; quantity: number })[];
};
const date = (s: string) => (s ? new Date(s).toLocaleDateString("tr-TR") : "—");
const amount = (p?: Price) =>
  p ? formatMoney(p.grossAmount, p.currency) : "Satışta yok";

import { useOwnerFeatures, type Feature } from "./capacityApi";

function Usage({ feature }: { feature: Feature }) {
  const [today] = useState(() => new Date());
  const q = feature.quota;
  if (!q || q.included == null) return null;
  const percent = q.included ? Math.min(100, (q.used * 100) / q.included) : 100;
  return (
    <Stack spacing={1}>
      <Typography variant="body2">
        {q.used} / {q.included} kullanıldı · {q.remaining} kaldı · Dönem sonu{" "}
        {date(q.periodEnd)}
      </Typography>
      <Typography variant="caption">
        Bu hızla ay sonu tahmini{" "}
        {Math.ceil(
          (q.used *
            new Date(today.getFullYear(), today.getMonth() + 1, 0).getDate()) /
            today.getDate(),
        )}{" "}
        kredi
      </Typography>
      <LinearProgress
        variant="determinate"
        value={percent}
        color={percent >= 80 ? "warning" : "primary"}
      />
      {percent >= 80 && (
        <Alert severity="warning">
          {percent === 100
            ? "Kota tükendi."
            : percent >= 95
              ? "Kotanızın en az %95’ini kullandınız."
              : "Kotanızın en az %80’ini kullandınız."}
        </Alert>
      )}
    </Stack>
  );
}

export function OwnerAddOnsPage() {
  const businesses = useOwnedBusinesses();
  const [selected, select] = useState("");
  const items = businesses.data?.items ?? [];
  const id = selected || items[0]?.id;
  if (businesses.isPending) return <LoadingState />;
  if (businesses.error) return <ErrorState error={businesses.error} />;
  if (!id) return <EmptyState label="İşletme bulunamadı." />;
  return (
    <Stack spacing={2}>
      <PageHeader title="Eklentiler" />
      <TextField
        select
        label="İşletme"
        value={id}
        onChange={(e) => select(e.target.value)}
      >
        {items.map((b) => (
          <MenuItem key={b.id} value={b.id}>
            {b.name}
          </MenuItem>
        ))}
      </TextField>
      <Store key={id} id={id} />
    </Stack>
  );
}

function Store({ id }: { id: string }) {
  const base = "/businesses/" + id;
  const client = useQueryClient();
  const key = ["owner", "addons", id];
  const [tab, show] = useState(0);
  const [page, setPage] = useState(1);
  const [product, choose] = useState<Product>();
  const [quantity, count] = useState(1);
  const features = useOwnerFeatures(id);
  const catalog = useQuery({
    queryKey: [...key, "catalog"],
    queryFn: ({ signal }) => ownerGetItem<Product[]>(base + "/addons", signal),
  });
  const subscription = useQuery({
    queryKey: [...key, "subscription"],
    queryFn: ({ signal }) =>
      ownerGetItem<Subscription | null>(base + "/subscription", signal),
  });
  const invoices = useQuery({
    queryKey: [...key, "payments", page],
    enabled: tab === 3,
    queryFn: ({ signal }) =>
      ownerGetList<Invoice>(
        base + "/subscription/payments?page=" + page,
        signal,
      ),
  });
  const action = useMutation({
    mutationFn: (fn: () => Promise<unknown>) => fn(),
    onSuccess: async () => {
      choose(undefined);
      await client.invalidateQueries({ queryKey: key });
    },
  });
  const sub = subscription.data;
  const price =
    sub?.billingPeriod === 1 ? product?.yearlyPrice : product?.monthlyPrice;
  const error =
    features.error ||
    catalog.error ||
    subscription.error ||
    (tab === 3 && invoices.error);
  if (error) return <ErrorState error={error} />;
  if (features.isPending || catalog.isPending || subscription.isPending)
    return <LoadingState />;
  const rows = (features.data ?? []).filter(
    (f) => tab !== 2 || f.quota?.included != null,
  );
  return (
    <>
      <Tabs
        value={tab}
        onChange={(_, v: number) => show(v)}
        variant="scrollable"
      >
        {[
          "Mağaza",
          "Özellikler",
          "Kullanım",
          "Faturalar",
          "Paketler ve denemeler",
        ].map((t) => (
          <Tab label={t} key={t} />
        ))}
      </Tabs>
      {!sub && (
        <Alert severity="info">Satın almak için aktif abonelik gerekir.</Alert>
      )}
      {!product && action.error && <ErrorState error={action.error} />}
      {tab === 4 && sub && <OwnerOffers key={id} id={id} />}
      {tab === 0 && (
        <>
          {sub && (
            <Typography variant="h6">
              Plan ve eklentiler ·{" "}
              {formatMoney(sub.totalGrossAmount ?? 0, sub.currency)} /{" "}
              {sub.billingPeriod ? "yıl" : "ay"}
            </Typography>
          )}
          {sub?.addOns.map((a) => (
            <Card key={a.id}>
              <CardContent>
                <Stack spacing={1}>
                  <strong>
                    {a.featureName} × {a.quantity} ·{" "}
                    {a.status === 4
                      ? "Plana dahil"
                      : formatMoney(a.totalGrossAmount, a.currency)}
                  </strong>
                  <span>
                    {date(a.startsAt)} – {date(a.endsAt)} ·{" "}
                    {a.cancelAtPeriodEnd
                      ? "İptal planlandı"
                      : a.status === 1
                        ? "Planlandı"
                        : "Aktif"}
                  </span>
                  {a.nextQuantity != null && (
                    <Alert severity="info">
                      Yeni dönemde {a.nextQuantity} paket kullanılacak.
                    </Alert>
                  )}
                  {!a.cancelAtPeriodEnd &&
                    a.status === 0 &&
                    ["SMS_REMINDER", "WHATSAPP_REMINDER"].includes(
                      a.featureCode,
                    ) && (
                      <form
                        key={a.nextQuantity ?? a.quantity}
                        onSubmit={(event) => {
                          event.preventDefault();
                          const amount = Number(
                            new FormData(event.currentTarget).get("amount"),
                          );
                          if (!Number.isSafeInteger(amount) || amount < 1)
                            return;
                          const question =
                            amount > a.quantity
                              ? "Artan paketler için kalan sürenin ücreti şimdi alınacak. Onaylıyor musunuz?"
                              : "Adet tercihi gelecek dönem uygulanacak. Onaylıyor musunuz?";
                          if (confirm(question))
                            action.mutate(() =>
                              ownerPutItem(
                                base + "/addons/" + a.id + "/quantity",
                                { quantity: amount },
                              ),
                            );
                        }}
                      >
                        <TextField
                          name="amount"
                          label="Paket adedi"
                          type="number"
                          size="small"
                          required
                          defaultValue={a.nextQuantity ?? a.quantity}
                        />
                        <Button type="submit" disabled={action.isPending}>
                          Adedi değiştir
                        </Button>
                      </form>
                    )}
                  {features.data
                    ?.filter((f) => f.code === a.featureCode)
                    .map((f) => (
                      <Usage key={f.code} feature={f} />
                    ))}
                  <Button
                    disabled={action.isPending}
                    onClick={() => {
                      const url = base + "/addons/" + a.id;
                      if (a.cancelAtPeriodEnd)
                        action.mutate(() => ownerPostItem(url + "/restore"));
                      else if (
                        confirm("Eklenti dönem sonunda iptal edilsin mi?")
                      )
                        action.mutate(() => ownerDeleteItem(url));
                    }}
                  >
                    {a.cancelAtPeriodEnd
                      ? "İptali geri al"
                      : "Dönem sonunda iptal"}
                  </Button>
                </Stack>
              </CardContent>
            </Card>
          ))}
          {!catalog.data?.length && (
            <EmptyState label="Satışta eklenti bulunamadı." />
          )}
          <Stack
            sx={{
              display: "grid",
              gridTemplateColumns:
                "repeat(auto-fit,minmax(min(100%,280px),1fr))",
              gap: 2,
            }}
          >
            {catalog.data?.map((p) => (
              <Card key={p.code}>
                <CardContent>
                  <Stack spacing={1}>
                    <Typography variant="h6">
                      {p.name}{" "}
                      <Chip
                        size="small"
                        label={
                          p.includedInPlan
                            ? "Planında var"
                            : p.purchased
                              ? "Satın alındı"
                              : "Yeni"
                        }
                      />
                    </Typography>
                    <span>{p.description}</span>
                    {p.defaultQuota != null && (
                      <span>Aylık kota {p.defaultQuota}</span>
                    )}
                    <span>
                      Aylık {amount(p.monthlyPrice)} · Yıllık{" "}
                      {amount(p.yearlyPrice)}
                    </span>
                    {p.includedInPlan || p.purchased ? (
                      <Button onClick={() => show(1)}>Yönet</Button>
                    ) : (
                      <Button
                        variant="outlined"
                        disabled={
                          !sub ||
                          !(sub.billingPeriod ? p.yearlyPrice : p.monthlyPrice)
                        }
                        onClick={() => {
                          action.reset();
                          choose(p);
                          count(1);
                        }}
                      >
                        Satın al
                      </Button>
                    )}
                  </Stack>
                </CardContent>
              </Card>
            ))}
          </Stack>
        </>
      )}
      {(tab === 1 || tab === 2) &&
        (!rows.length ? (
          <EmptyState label="Kayıt bulunamadı." />
        ) : (
          rows.map((f) => (
            <Card key={f.code}>
              <CardContent>
                <Stack
                  direction="row"
                  sx={{ alignItems: "center", justifyContent: "space-between" }}
                >
                  <strong>{f.name}</strong>
                  {!f.kind ? (
                    <Chip label="Temel · Kilitli" />
                  ) : f.canDisable ? (
                    <Switch
                      checked={f.isEnabled}
                      disabled={action.isPending}
                      onChange={(_, enabled) => {
                        if (
                          enabled ||
                          confirm(
                            "Bu özellik kapatılsın mı? Faturalama etkilenmez.",
                          )
                        )
                          action.mutate(() =>
                            ownerPutItem(
                              base + "/features/" + f.code + "/preference",
                              { enabled },
                            ),
                          );
                      }}
                    />
                  ) : f.isEnabled ? (
                    "Açık"
                  ) : (
                    <Button onClick={() => show(0)}>
                      Kilitli · Mağazaya git
                    </Button>
                  )}
                </Stack>
                <Usage feature={f} />
              </CardContent>
            </Card>
          ))
        ))}
      {tab === 3 &&
        (invoices.isPending ? (
          <LoadingState />
        ) : (
          <>
            {!invoices.data?.items.length && (
              <EmptyState label="Fatura bulunamadı." />
            )}
            {invoices.data?.items.map((i) => (
              <Card key={i.id}>
                <CardContent>
                  <strong>
                    {i.isRefund ? "İade" : "Abonelik"} · {date(i.periodStart)} –{" "}
                    {date(i.periodEnd)}
                  </strong>
                  {i.lines.map((l, j) => (
                    <p key={j}>
                      {l.description} × {l.quantity} ·{" "}
                      {formatMoney(l.grossAmount, i.currency)}
                    </p>
                  ))}
                  KDV {formatMoney(i.vatAmount, i.currency)} · Toplam{" "}
                  {amount(i)}
                </CardContent>
              </Card>
            ))}
            <Stack direction="row">
              <Button disabled={page === 1} onClick={() => setPage(page - 1)}>
                Önceki
              </Button>
              <Button
                disabled={!invoices.data?.pagination?.hasMore}
                onClick={() => setPage(page + 1)}
              >
                Sonraki
              </Button>
            </Stack>
          </>
        ))}
      <Dialog
        open={!!product}
        onClose={() => !action.isPending && choose(undefined)}
      >
        <DialogTitle>
          {product?.name} · {sub?.billingPeriod ? "Yıllık" : "Aylık"}
        </DialogTitle>
        <DialogContent>
          {action.error && <ErrorState error={action.error} />}
          {product?.unit === 1 && (
            <TextField
              type="number"
              label="Adet"
              margin="normal"
              value={quantity}
              onChange={(e) => count(Number(e.target.value))}
            />
          )}
          {price && (
            <p>
              Net {formatMoney(price.netAmount * quantity, price.currency)} +
              KDV {formatMoney(price.vatAmount * quantity, price.currency)} ={" "}
              {formatMoney(price.grossAmount * quantity, price.currency)}
            </p>
          )}
          Aboneliğinizle birlikte yenilenir. Özelliği kapatmak faturalamayı
          durdurmaz.
        </DialogContent>
        <DialogActions>
          <Button disabled={action.isPending} onClick={() => choose(undefined)}>
            Vazgeç
          </Button>
          <Button
            disabled={
              !price ||
              action.isPending ||
              !Number.isInteger(quantity) ||
              quantity < 1
            }
            onClick={() =>
              action.mutate(() =>
                ownerPostItem(base + "/addons", {
                  featureCode: product?.code,
                  billingPeriod: sub?.billingPeriod,
                  quantity,
                }),
              )
            }
          >
            Satın almayı onayla
          </Button>
        </DialogActions>
      </Dialog>
    </>
  );
}
