import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Button,
  Card,
  CardContent,
  Chip,
  LinearProgress,
  MenuItem,
  Stack,
  Switch,
  Tab,
  Tabs,
  TextField,
  Typography,
} from "@mui/material";
import { getItem, postItem, putItem } from "../../../shared/api/client";
import { ErrorState } from "../../../shared/components/states";
import { formatMoney } from "../../owner/types";
import type { FeatureDefinitionDto, SubscriptionPlanDto } from "../types";

type Definition = FeatureDefinitionDto & {
  kind: number;
  unit: number;
  defaultQuota: number | null;
  groupName: string | null;
  sortOrder: number;
  icon: string | null;
  isConfigurable: boolean;
};
type Price = {
  id: string;
  billingPeriod: number;
  validFrom: string;
  validTo: string;
  netAmount: number;
  vatRate: number;
  grossAmount: number;
  currency: string;
};
type Income = {
  featureId: string;
  featureName: string;
  mrr: number;
  using: number;
  paying: number;
  trials: number;
  overrides: number;
  lastUsed: string | null;
  cancelScheduled: number;
  providerCost: number;
  activeBusinessCount: number;
  periodUsage: number;
  currency: string;
};
type Access = {
  code: string;
  name: string;
  source: number;
  isEnabled: boolean;
  quota: number | null;
  used: number;
};
type Addition = {
  id: string;
  featureName: string;
  startsAt: string;
  endsAt: string;
  status: number;
  cancelAtPeriodEnd: boolean;
  totalGrossAmount: number;
  currency: string;
};
const blank: Definition = {
  id: "",
  name: "",
  code: "",
  kind: 1,
  unit: 0,
  defaultQuota: null,
  groupName: "",
  sortOrder: 0,
  icon: "",
  isConfigurable: true,
  isActive: true,
};
const periods = ["Aylık", "Yıllık"];
const nullable = (s: string) => (s === "" ? null : Number(s));
const row = {
  display: "flex",
  flexWrap: "wrap",
  alignItems: "center",
  gap: 1,
} as const;
const date = (s: string) => (s ? new Date(s).toLocaleDateString("tr-TR") : "—");

export function FeaturePanel({
  plans,
  manage,
}: {
  plans: SubscriptionPlanDto[];
  manage: boolean;
}) {
  const client = useQueryClient();
  const [tab, setTab] = useState(0);
  const [edit, set] = useState<Definition>();
  const [id, select] = useState("");
  const query = useQuery({
    queryKey: ["subscriptions", "definitions"],
    queryFn: () => getItem<Definition[]>("/features"),
  });
  const revenue = useQuery({
    queryKey: ["subscriptions", "income"],
    queryFn: () =>
      getItem<{ features: Income[]; totalMrr: number }>(
        "/reports/feature-revenue",
      ),
  });
  const definitions = query.data ?? [];
  const income = revenue.data?.features ?? [];
  const prices = useQuery({
    queryKey: ["subscriptions", "prices", id],
    enabled: !!id,
    queryFn: () => getItem<Price[]>("/features/" + id + "/prices"),
  });
  const save = useMutation({
    mutationFn: (fn: () => Promise<unknown>) => fn(),
    onSuccess: async () => {
      set(undefined);
      await client.invalidateQueries({ queryKey: ["subscriptions"] });
    },
  });
  const [changes, change] = useState<
    Record<string, SubscriptionPlanDto["features"]>
  >({});
  const matrix = (plan: SubscriptionPlanDto) =>
    changes[plan.id] ??
    definitions.map(
      (d) =>
        plan.features.find((f) => f.featureCode === d.code) ?? {
          featureCode: d.code,
          isEnabled: d.kind === 0,
          includedQuota: null,
        },
    );
  const error = query.error || save.error || prices.error || revenue.error;
  return (
    <Card sx={{ my: 2 }}>
      <CardContent>
        <Stack spacing={2}>
          <Tabs
            value={tab}
            onChange={(_, n: number) => setTab(n)}
            variant="scrollable"
          >
            {["Özellikler", "Plan matrisi", "Fiyatlandırma", "Gelir"].map(
              (t) => (
                <Tab key={t} label={t} />
              ),
            )}
          </Tabs>
          {error && <ErrorState error={error} />}
          {tab === 0 && (
            <>
              {manage && (
                <Button onClick={() => set(blank)}>Yeni özellik</Button>
              )}
              {edit && (
                <Stack spacing={2}>
                  <TextField
                    label="Kod"
                    disabled={!!edit.id}
                    value={edit.code}
                    onChange={(e) =>
                      set({ ...edit, code: e.target.value.toUpperCase() })
                    }
                  />
                  <TextField
                    label="Ad"
                    value={edit.name}
                    onChange={(e) => set({ ...edit, name: e.target.value })}
                  />
                  <TextField
                    label="Açıklama"
                    value={edit.description ?? ""}
                    onChange={(e) =>
                      set({ ...edit, description: e.target.value })
                    }
                  />
                  <div style={row}>
                    <TextField
                      label="Grup"
                      value={edit.groupName ?? ""}
                      onChange={(e) =>
                        set({ ...edit, groupName: e.target.value })
                      }
                    />
                    <TextField
                      label="Simge"
                      value={edit.icon ?? ""}
                      onChange={(e) => set({ ...edit, icon: e.target.value })}
                    />
                    <TextField
                      label="Sıra"
                      type="number"
                      value={edit.sortOrder}
                      onChange={(e) =>
                        set({ ...edit, sortOrder: +e.target.value })
                      }
                    />
                    <TextField
                      select
                      label="Tür"
                      disabled={!!edit.id}
                      value={edit.kind}
                      onChange={(e) =>
                        set({
                          ...edit,
                          kind: +e.target.value,
                          isConfigurable: !!+e.target.value,
                        })
                      }
                    >
                      <MenuItem value={0}>Temel</MenuItem>
                      <MenuItem value={1}>Eklenti</MenuItem>
                    </TextField>
                    <TextField
                      select
                      label="Birim"
                      value={edit.unit}
                      onChange={(e) => set({ ...edit, unit: +e.target.value })}
                    >
                      {["Yok", "Mesaj", "Randevu", "Çalışan"].map((t, i) => (
                        <MenuItem key={t} value={i}>
                          {t}
                        </MenuItem>
                      ))}
                    </TextField>
                    <TextField
                      label="Kota"
                      type="number"
                      value={edit.defaultQuota ?? ""}
                      onChange={(e) =>
                        set({ ...edit, defaultQuota: nullable(e.target.value) })
                      }
                    />
                    <label>
                      Aktif
                      <Switch
                        disabled={!edit.kind}
                        checked={edit.isActive}
                        onChange={(_, v) => set({ ...edit, isActive: v })}
                      />
                    </label>
                    <label>
                      İşletme kapatabilir
                      <Switch
                        disabled={!edit.kind}
                        checked={edit.isConfigurable}
                        onChange={(_, v) => set({ ...edit, isConfigurable: v })}
                      />
                    </label>
                    <Button onClick={() => set(undefined)}>Vazgeç</Button>
                    <Button
                      variant="contained"
                      disabled={!edit.name || !edit.code || save.isPending}
                      onClick={() =>
                        save.mutate(() =>
                          edit.id
                            ? putItem("/features/" + edit.id, edit)
                            : postItem("/features", edit),
                        )
                      }
                    >
                      Kaydet
                    </Button>
                  </div>
                </Stack>
              )}
              {Array.from(new Set(definitions.map((d) => d.groupName))).map(
                (group) => (
                  <Stack key={group ?? "other"} spacing={1}>
                    <Typography variant="h6">{group || "Diğer"}</Typography>
                    {definitions
                      .filter((d) => d.groupName === group)
                      .map((d) => (
                        <div key={d.id} style={row}>
                          <strong>{d.name}</strong>
                          <Chip
                            size="small"
                            label={
                              !d.kind
                                ? "Temel"
                                : d.isActive
                                  ? "Eklenti"
                                  : "Devre dışı"
                            }
                          />
                          {d.kind === 1 && (
                            <>
                              {income.find((i) => i.featureId === d.id)
                                ?.activeBusinessCount ?? 0}{" "}
                              işletme{" "}
                              <Button
                                onClick={() => {
                                  select(d.id);
                                  setTab(2);
                                }}
                              >
                                Fiyatlar
                              </Button>
                            </>
                          )}
                          {manage && (
                            <Button
                              onClick={() => {
                                set(d);
                                window.scrollTo({ top: 0, behavior: "smooth" });
                              }}
                            >
                              Düzenle
                            </Button>
                          )}
                        </div>
                      ))}
                  </Stack>
                ),
              )}
            </>
          )}
          {tab === 1 && (
            <div style={{ overflowX: "auto" }}>
              <table style={{ width: "100%" }}>
                <thead>
                  <tr>
                    <th>Özellik</th>
                    {plans.map((p) => (
                      <th key={p.id}>
                        {p.name}
                        {manage && (
                          <Button
                            disabled={!changes[p.id] || save.isPending}
                            onClick={() =>
                              save.mutate(
                                () =>
                                  putItem(
                                    "/subscription-plans/" + p.id + "/features",
                                    { features: matrix(p) },
                                  ),
                                {
                                  onSuccess: () =>
                                    change((prev) =>
                                      Object.fromEntries(
                                        Object.entries(prev).filter(
                                          ([k]) => k !== p.id,
                                        ),
                                      ),
                                    ),
                                },
                              )
                            }
                          >
                            Kaydet
                          </Button>
                        )}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {definitions.map((d) => (
                    <tr key={d.id}>
                      <td>{d.name}</td>
                      {plans.map((p) => {
                        const items = matrix(p);
                        const f = items.find((x) => x.featureCode === d.code);
                        if (!f) return <td key={p.id} />;
                        const update = (value: typeof f) =>
                          change({
                            ...changes,
                            [p.id]: items.map((x) => (x === f ? value : x)),
                          });
                        return (
                          <td key={p.id} style={{ whiteSpace: "nowrap" }}>
                            <Switch
                              disabled={!d.kind || !manage || save.isPending}
                              checked={!d.kind || f.isEnabled}
                              onChange={(_, v) =>
                                update({ ...f, isEnabled: v })
                              }
                            />
                            <TextField
                              size="small"
                              sx={{ width: 120 }}
                              type="number"
                              label="Kota"
                              disabled={
                                !manage ||
                                !d.kind ||
                                !f.isEnabled ||
                                save.isPending
                              }
                              value={f.includedQuota ?? ""}
                              onChange={(e) =>
                                update({
                                  ...f,
                                  includedQuota: nullable(e.target.value),
                                })
                              }
                            />
                          </td>
                        );
                      })}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {tab === 2 && (
            <>
              <TextField
                select
                label="Eklenti"
                value={id}
                onChange={(e) => select(e.target.value)}
              >
                {definitions
                  .filter((d) => d.kind)
                  .map((d) => (
                    <MenuItem key={d.id} value={d.id}>
                      {d.name}
                    </MenuItem>
                  ))}
              </TextField>
              {manage && id && (
                <form
                  key={id}
                  style={row}
                  onSubmit={(e) => {
                    e.preventDefault();
                    const data = new FormData(e.currentTarget);
                    const start = data.get("start");
                    save.mutate(() =>
                      postItem("/features/" + id + "/prices", {
                        billingPeriod: Number(data.get("period")),
                        netAmount: Number(data.get("net")),
                        vatRate: Number(data.get("vat")),
                        validFrom: start
                          ? new Date(String(start)).toISOString()
                          : null,
                      }),
                    );
                  }}
                >
                  <TextField
                    select
                    name="period"
                    label="Dönem"
                    defaultValue={0}
                  >
                    {periods.map((t, i) => (
                      <MenuItem value={i} key={t}>
                        {t}
                      </MenuItem>
                    ))}
                  </TextField>
                  <TextField
                    name="net"
                    required
                    label="Net TL"
                    type="number"
                    slotProps={{ htmlInput: { step: 0.01, min: 0 } }}
                  />
                  <TextField
                    name="vat"
                    required
                    defaultValue={20}
                    label="KDV %"
                    type="number"
                  />
                  <TextField
                    name="start"
                    label="Başlangıç"
                    type="datetime-local"
                    slotProps={{ inputLabel: { shrink: true } }}
                  />
                  <Button type="submit" disabled={save.isPending}>
                    Yeni fiyat ekle
                  </Button>
                </form>
              )}
              {prices.data?.map((p) => (
                <div key={p.id}>
                  {periods[p.billingPeriod]} · {date(p.validFrom)} –{" "}
                  {date(p.validTo)} · Net {p.netAmount} + %{p.vatRate} KDV ·{" "}
                  {formatMoney(p.grossAmount, p.currency)}
                </div>
              ))}
            </>
          )}
          {tab === 3 && (
            <>
              <Typography variant="h6">
                Aylık tekrarlayan net gelir ·{" "}
                {formatMoney(revenue.data?.totalMrr ?? 0)}
              </Typography>
              <Button href="/audit">Değişiklik geçmişi</Button>
              {!income.length && <span>Aktif eklenti bulunamadı.</span>}
              <table>
                <thead>
                  <tr>
                    <th>Eklenti</th>
                    <th>Aktif / ödeme yapan</th>
                    <th>Deneme / özel hak</th>
                    <th>Kullanan / kredi</th>
                    <th>Son kullanım</th>
                    <th>İptal planı</th>
                    <th>Mesaj maliyeti</th>
                    <th>Aylık gelir</th>
                  </tr>
                </thead>
                <tbody>
                  {income.map((i) => (
                    <tr key={i.featureId}>
                      <td>
                        {i.featureName}
                        <LinearProgress
                          variant="determinate"
                          value={(100 * i.mrr) / (revenue.data?.totalMrr || 1)}
                        />
                      </td>
                      <td>
                        {i.activeBusinessCount} / {i.paying}
                      </td>
                      <td>
                        {i.trials} / {i.overrides}
                      </td>
                      <td>
                        {i.using} / {i.periodUsage}
                      </td>
                      <td>{i.lastUsed ? date(i.lastUsed) : "—"}</td>
                      <td>{i.cancelScheduled}</td>
                      <td>{formatMoney(i.providerCost ?? 0, "TRY")}</td>
                      <td>{formatMoney(i.mrr, i.currency)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          )}
        </Stack>
      </CardContent>
    </Card>
  );
}

export function BusinessFeatures({
  id,
  manage,
}: {
  id: string;
  manage: boolean;
}) {
  const client = useQueryClient();
  const path = "/businesses/" + id;
  const access = useQuery({
    queryKey: ["subscriptions", "access", id],
    queryFn: () => getItem<{ features: Access[] }>(path + "/entitlements"),
  });
  const addons = useQuery({
    queryKey: ["subscriptions", "addons", id],
    queryFn: () => getItem<Addition[]>(path + "/addons"),
  });
  const action = useMutation({
    mutationFn: (fn: () => Promise<unknown>) => fn(),
    onSuccess: () => client.invalidateQueries({ queryKey: ["subscriptions"] }),
  });
  const discovery = useQuery({
    queryKey: ["subscriptions", "discovery", id],
    enabled: manage,
    queryFn: () =>
      getItem<{
        isFeatured: boolean;
        featuredUntil: string;
        referrals: { code: string; count: number }[];
        replies: { id: string; text: string }[];
      }>(path + "/discovery"),
  });
  const overrides = useQuery({
    queryKey: ["subscriptions", "overrideActions", id],
    enabled: manage,
    queryFn: () =>
      getItem<{ id: string; featureCode: string; reason: string }[]>(
        path + "/features",
      ),
  });
  const remove = (url: string) => {
    const reason = prompt("Kaldırma gerekçesi");
    if (reason?.trim()) action.mutate(() => postItem(path + url, { reason }));
  };
  const error =
    action.error ||
    access.error ||
    addons.error ||
    discovery.error ||
    overrides.error;
  return (
    <Stack spacing={1} sx={{ my: 2 }}>
      <Typography variant="h6">
        İşletme özellikleri <Button href="/audit">Denetim geçmişi</Button>
      </Typography>
      {error && <ErrorState error={error} />}
      {discovery.data && (
        <>
          <form
            style={row}
            key={String(discovery.data.isFeatured)}
            onSubmit={(e) => {
              e.preventDefault();
              const form = new FormData(e.currentTarget);
              const until = form.get("until");
              action.mutate(() =>
                putItem(path + "/featured", {
                  isFeatured: form.has("featured"),
                  featuredUntil: until
                    ? new Date(String(until)).toISOString()
                    : null,
                  reason: form.get("reason"),
                }),
              );
            }}
          >
            <label>
              Keşifte öne çıkar
              <Switch
                name="featured"
                defaultChecked={discovery.data.isFeatured}
              />
            </label>
            <TextField
              name="until"
              label="Bitiş"
              type="datetime-local"
              defaultValue={
                discovery.data.featuredUntil
                  ? new Date(
                      new Date(discovery.data.featuredUntil).getTime() -
                        new Date(
                          discovery.data.featuredUntil,
                        ).getTimezoneOffset() *
                          60000,
                    )
                      .toISOString()
                      .slice(0, 16)
                  : ""
              }
              slotProps={{ inputLabel: { shrink: true } }}
            />
            <TextField name="reason" label="Gerekçe" required />
            <Button disabled={action.isPending} type="submit">
              Kaydet
            </Button>
          </form>
          <details>
            <summary>Davet raporu ve yorum yanıtları</summary>
            {discovery.data.referrals.map((x) => (
              <p key={x.code}>
                {x.code} · {x.count} davet
              </p>
            ))}
            {discovery.data.replies.map((x) => (
              <p key={x.id}>
                {x.text}{" "}
                <Button
                  disabled={action.isPending}
                  onClick={() => remove("/review-replies/" + x.id + "/remove")}
                >
                  Yayından kaldır
                </Button>
              </p>
            ))}
          </details>
          {overrides.data?.map((x) => (
            <div key={x.id}>
              {x.featureCode} · {x.reason}{" "}
              <Button
                disabled={action.isPending}
                onClick={() => remove("/feature-overrides/" + x.id + "/revoke")}
              >
                İstisnayı kaldır
              </Button>
            </div>
          ))}
        </>
      )}
      {access.data?.features.map((f) => (
        <div key={f.code} style={row}>
          <strong>{f.name}</strong>
          <Chip
            label={f.isEnabled ? "Açık" : "Kapalı"}
            color={f.isEnabled ? "success" : "default"}
            size="small"
          />
          {
            [
              "Hak yok",
              "Temel",
              "Plan",
              "Eklenti",
              "Yönetici",
              "İşletme tercihi",
            ][f.source]
          }
          {f.quota != null && (
            <>
              {f.used}/{f.quota}
              <LinearProgress
                sx={{ width: 100 }}
                variant="determinate"
                value={Math.min(100, (100 * f.used) / (f.quota || 1))}
              />
            </>
          )}
          {manage && !f.source && (
            <Button
              disabled={action.isPending}
              onClick={() => {
                const reason = prompt("Eklenti tanımlama gerekçesi");
                if (!reason) return;
                const period = prompt(
                  "Dönem seçin (aylık veya yıllık)",
                  "aylık",
                );
                if (period === "aylık" || period === "yıllık")
                  action.mutate(() =>
                    postItem(path + "/addons", {
                      featureCode: f.code,
                      reason,
                      billingPeriod: period === "yıllık" ? 1 : 0,
                    }),
                  );
              }}
            >
              Ekle
            </Button>
          )}
        </div>
      ))}
      {addons.data?.map((a) => (
        <div style={row} key={a.id}>
          {a.featureName} · {date(a.startsAt)} – {date(a.endsAt)} ·{" "}
          {formatMoney(a.totalGrossAmount, a.currency)} ·{" "}
          {a.cancelAtPeriodEnd
            ? "İptal planlandı"
            : ["Aktif", "Planlı", "İptal", "Sona erdi", "Plana dahil"][
                a.status
              ]}
          {manage &&
            a.status === 0 &&
            [false, true].map((immediate) => (
              <Button
                key={String(immediate)}
                disabled={
                  action.isPending || (!immediate && a.cancelAtPeriodEnd)
                }
                onClick={() => {
                  if (
                    confirm(
                      immediate
                        ? "Hemen iptal edilip orantılı iade yapılsın mı?"
                        : "Dönem sonunda iptal edilsin mi?",
                    )
                  )
                    action.mutate(() =>
                      postItem(path + "/addons/" + a.id + "/cancel", {
                        immediate,
                      }),
                    );
                }}
              >
                {immediate ? "Hemen iptal" : "Dönem sonunda iptal"}
              </Button>
            ))}
        </div>
      ))}
    </Stack>
  );
}
