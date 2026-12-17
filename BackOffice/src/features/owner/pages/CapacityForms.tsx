import type { useAction } from "./capacityApi";
import { type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import {
  Alert,
  Button,
  Checkbox,
  FormControlLabel,
  LinearProgress,
  MenuItem,
  Stack,
  TextField,
} from "@mui/material";
import { ownerGetList } from "../api/ownerClient";
import { ErrorState } from "../../../shared/components/states";
import {
  formatDateTime,
  type OwnerServiceListItem,
  type OwnerEmployeeListItem,
} from "../types";

export type Props = { id: string };
export type Named = { id: string; name: string };
export function Feedback({ action }: { action: ReturnType<typeof useAction> }) {
  if (action.error) return <ErrorState error={action.error} />;
  if (action.isPending) return <LinearProgress />;
  if (!action.isSuccess) return null;
  return (
    <Alert severity={action.data?.skipped?.length ? "warning" : "success"}>
      {action.data?.created
        ? action.data.created.length + " randevu oluşturuldu."
        : action.data?.moved != null
          ? action.data.moved + " randevu taşındı."
          : "İşlem tamamlandı."}
      {action.data?.skipped?.map((s) => (
        <div key={s.date}>
          {formatDateTime(s.date)} · {s.message}{" "}
          {s.alternatives?.map((x) => formatDateTime(x)).join(" · ")}
        </div>
      ))}
    </Alert>
  );
}
export function Form({
  children,
  submit,
  label = "Kaydet",
  busy = false,
}: {
  children: ReactNode;
  submit: (data: FormData) => void;
  label?: string;
  busy?: boolean;
}) {
  return (
    <Stack
      component="form"
      direction="row"
      sx={{ gap: 2, flexWrap: "wrap", alignItems: "center", my: 1 }}
      onSubmit={(e) => {
        e.preventDefault();
        submit(new FormData(e.currentTarget));
      }}
    >
      {children}
      <Button type="submit" variant="contained" disabled={busy}>
        {label}
      </Button>
    </Stack>
  );
}
export function Field({
  name,
  label,
  type = "text",
  value,
  optional = false,
}: {
  name: string;
  label: string;
  type?: string;
  value?: string | number | null;
  optional?: boolean;
}) {
  return (
    <TextField
      size="small"
      type={type}
      name={name}
      label={label}
      defaultValue={value ?? ""}
      required={!optional}
      slotProps={{ inputLabel: { shrink: true } }}
    />
  );
}
export function Select({
  name,
  label,
  items,
  optional = false,
}: {
  name: string;
  label: string;
  items: Named[];
  optional?: boolean;
}) {
  return (
    <TextField
      size="small"
      select
      required={!optional}
      sx={{ minWidth: 165 }}
      name={name}
      label={label}
      defaultValue=""
    >
      {optional && <MenuItem value="">Tümü</MenuItem>}
      {items.map((x) => (
        <MenuItem key={x.id} value={x.id}>
          {x.name}
        </MenuItem>
      ))}
    </TextField>
  );
}
export function Target({
  id,
  staff = false,
  optional = false,
}: Props & { staff?: boolean; optional?: boolean }) {
  const items = useQuery({
    queryKey: ["capacity", id, "targets", staff],
    queryFn: async () =>
      staff
        ? (
            await ownerGetList<OwnerEmployeeListItem>(
              "/businesses/" + id + "/employees?pageSize=100",
            )
          ).items.map((e) => ({
            id: e.id,
            name: e.firstName + " " + e.lastName,
          }))
        : (
            await ownerGetList<OwnerServiceListItem>(
              "/businesses/" + id + "/services?pageSize=100",
            )
          ).items,
  });
  return items.error ? (
    <ErrorState error={items.error} />
  ) : (
    <Select
      name={staff ? "employeeId" : "serviceId"}
      label={staff ? "Çalışan" : "Hizmet"}
      items={items.data ?? []}
      optional={optional}
    />
  );
}
export function Check({
  name,
  label,
  on,
}: {
  name: string;
  label: string;
  on?: boolean;
}) {
  return (
    <FormControlLabel
      label={label}
      control={<Checkbox name={name} defaultChecked={on} />}
    />
  );
}
