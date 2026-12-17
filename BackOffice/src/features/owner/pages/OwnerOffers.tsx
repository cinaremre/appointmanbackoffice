import { useRef } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Alert,
  Button,
  Card,
  CardContent,
  Stack,
  Typography,
} from "@mui/material";
import { ownerGetItem, ownerRequest } from "../api/ownerClient";
import { ErrorState, LoadingState } from "../../../shared/components/states";
import { formatDateTime, formatMoney } from "../types";

type Offers = {
  period: number;
  trials: {
    code: string;
    name: string;
    days: number;
    quota?: number;
    endsAt?: string;
    running: boolean;
    eligible: boolean;
  }[];
  bundles: {
    code: string;
    name: string;
    version: string;
    currency: string;
    total: number;
    included: string[];
    lines: {
      name: string;
      code: string;
      net: number;
      gross: number;
      vatRate: number;
    }[];
  }[];
};

export function OwnerOffers({ id }: { id: string }) {
  const client = useQueryClient();
  const base = "/capacity/offers";
  const suffix = "?businessId=" + id;
  const keys = useRef(new Map<string, string>());
  const query = useQuery({
    queryKey: ["owner", "addons", id, "offers"],
    queryFn: ({ signal }) => ownerGetItem<Offers>(base + suffix, signal),
  });
  const action = useMutation({
    mutationFn: async ({
      path,
      version,
    }: {
      path: string;
      version?: string;
    }) => {
      if (version && !keys.current.has(version))
        keys.current.set(version, crypto.randomUUID());
      return ownerRequest(base + path + suffix, {
        method: "POST",
        key: version ? keys.current.get(version) : undefined,
        body: version ? { version, confirm: true } : undefined,
      });
    },
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["owner", "addons", id] });
      await client.invalidateQueries({ queryKey: ["capacity", id] });
    },
    onError: () => void query.refetch(),
  });
  if (query.error) return <ErrorState error={query.error} />;
  const offers = query.data;
  if (!offers) return <LoadingState />;
  return (
    <Stack spacing={2}>
      <Alert severity="info">
        Her eklenti bir kez denenebilir. Deneme bitince ücret alınmaz.
        Paketlerde yalnızca aşağıdaki kalemler ücretlendirilir ve her eklenti
        ayrı ayrı iptal edilebilir.
      </Alert>
      {action.error && <ErrorState error={action.error} />}
      {action.isSuccess && (
        <Alert severity="success">Eklenti hakları güncellendi.</Alert>
      )}
      <Typography variant="h6">Denemeler</Typography>
      {offers.trials
        .filter((x) => x.running || x.eligible)
        .map((x) => (
          <Card variant="outlined" key={x.code}>
            <CardContent>
              <Typography>
                {x.name} · {x.days} gün{" "}
                {x.quota != null ? "· " + x.quota + " kredi" : ""}
              </Typography>
              {x.running && x.endsAt ? (
                <Typography>Bitiş {formatDateTime(x.endsAt)}</Typography>
              ) : (
                <Button
                  disabled={action.isPending}
                  onClick={() => action.mutate({ path: "/trials/" + x.code })}
                >
                  Ücretsiz dene
                </Button>
              )}
            </CardContent>
          </Card>
        ))}
      <Typography variant="h6">Eklenti paketleri</Typography>
      {!offers.bundles.length && (
        <Typography>Yeni ücretli eklenti bulunmuyor.</Typography>
      )}
      {offers.bundles.map((pack) => (
        <Card variant="outlined" key={pack.code}>
          <CardContent>
            <Typography variant="h6">
              {pack.name} · {formatMoney(pack.total, pack.currency)} /{" "}
              {offers.period === 1 ? "yıl" : "ay"}
            </Typography>
            {pack.lines.map((x) => (
              <Typography key={x.code}>
                {x.name} · {formatMoney(x.net, pack.currency)} + %{x.vatRate}{" "}
                KDV = {formatMoney(x.gross, pack.currency)}
              </Typography>
            ))}
            {!!pack.included.length && (
              <Typography>
                Mevcut haklarınızdan gelenler · {pack.included.join(", ")}
              </Typography>
            )}
            <Button
              disabled={action.isPending}
              onClick={() => {
                if (
                  confirm(
                    pack.name +
                      " paketindeki listelenen eklentiler için " +
                      formatMoney(pack.total, pack.currency) +
                      " şimdi tahsil edilecek. Abonelikle birlikte yenilenmesini onaylıyor musunuz?",
                  )
                )
                  action.mutate({
                    path: "/packages/" + pack.code,
                    version: pack.version,
                  });
              }}
            >
              Paketi satın al
            </Button>
          </CardContent>
        </Card>
      ))}
    </Stack>
  );
}
