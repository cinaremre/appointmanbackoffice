import { useState, type ReactNode } from "react";
import {
  Alert,
  Button,
  Card,
  CardContent,
  MenuItem,
  Stack,
  Tab,
  Tabs,
  TextField,
} from "@mui/material";
import { useOwnedBusinesses } from "../api/ownerClient";
import {
  ErrorState,
  LoadingState,
  PageHeader,
  EmptyState,
} from "../../../shared/components/states";
import { useOwnerFeatures } from "./capacityApi";
import { type Props } from "./CapacityForms";

import { Policy, Referrals } from "./CapacityCustomers";
import { Waitlist, Groups, Queue, Series, Resources } from "./CapacitySchedule";
import { Messages } from "./CapacityMessaging";
import { Openings } from "./CapacityOpenings";
import { Prices, Analytics } from "./CapacityReports";
export { Analytics } from "./CapacityReports";
export { Risk, ReviewResponse, CreateSale } from "./CapacityCustomers";
export { MoveSeriesForm } from "./CapacitySchedule";

export function OwnerCapacityPage() {
  const list = useOwnedBusinesses();
  const [choice, select] = useState("");
  const businesses = list.data?.items ?? [];
  const id = choice || businesses[0]?.id;
  if (list.isPending) return <LoadingState />;
  if (list.error) return <ErrorState error={list.error} />;
  if (!id) return <EmptyState label="İşletme bulunamadı." />;
  return (
    <Stack spacing={2}>
      <PageHeader title="Kapasite ve randevu yönetimi" />
      <TextField
        select
        label="İşletme"
        value={id}
        onChange={(e) => select(e.target.value)}
      >
        {businesses.map((b) => (
          <MenuItem key={b.id} value={b.id}>
            {b.name}
          </MenuItem>
        ))}
      </TextField>
      <Workspace key={id} id={id} />
    </Stack>
  );
}

function Workspace({ id }: Props) {
  const [label, show] = useState("Politika");
  const features = useOwnerFeatures(id);
  const tabs: [string, string, ReactNode][] = [
    [
      "Kapasite merkezi",
      "ADVANCED_REPORTING",
      <Openings key="gaps" id={id} go={show} />,
    ],
    ["Politika", "", <Policy key="Policy" id={id} />],
    ["Teyit ve mesajlar", "", <Messages key="Messages" id={id} />],
    ["Bekleme listesi", "", <Waitlist key="Waitlist" id={id} />],
    ["Analiz", "ADVANCED_REPORTING", <Analytics key="Analytics" id={id} />],
    ["Fiyatlar", "DYNAMIC_PRICING", <Prices key="Prices" id={id} />],
    ["Seriler", "RECURRING_APPOINTMENTS", <Series key="Series" id={id} />],
    ["Davetler", "", <Referrals key="Referrals" id={id} />],
    ["Kaynaklar", "RESOURCE_CAPACITY", <Resources key="Resources" id={id} />],
    ["Gruplar", "GROUP_BOOKINGS", <Groups key="Groups" id={id} />],
    ["Sıra", "WALKIN_QUEUE", <Queue key="Queue" id={id} />],
  ];
  const tab = tabs.findIndex(([name]) => name === label);
  if (features.error) return <ErrorState error={features.error} />;
  if (features.isPending) return <LoadingState />;
  const enabled = (code: string) =>
    !code || features.data.some((f) => f.code === code && f.isEnabled);
  return (
    <Card>
      <CardContent>
        <Tabs
          variant="scrollable"
          value={tab}
          onChange={(_, v: number) => show(tabs[v][0])}
        >
          {tabs.map(([label, code]) => (
            <Tab
              key={label}
              label={label + (enabled(code) ? "" : " · Kilitli")}
            />
          ))}
        </Tabs>
        <Stack spacing={2} sx={{ pt: 3 }}>
          {enabled(tabs[tab][1]) ? (
            tabs[tab][2]
          ) : (
            <Alert
              severity="info"
              action={<Button href="/owner/addons">Eklentiler</Button>}
            >
              Bu özellik işletmeniz için kapalı.
            </Alert>
          )}
        </Stack>
      </CardContent>
    </Card>
  );
}
