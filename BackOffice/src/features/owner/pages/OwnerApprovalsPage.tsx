import { useState } from "react";
import type { SyntheticEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Alert,
  Box,
  Button,
  Chip,
  MenuItem,
  Snackbar,
  Stack,
  Tab,
  Tabs,
  TextField,
  Typography,
} from "@mui/material";
import { ApiError } from "../../../shared/api/client";
import { toQueryString } from "../../../shared/api/types";
import { DataTable } from "../../../shared/components/DataTable";
import type { DataTableColumn } from "../../../shared/components/DataTable";
import { ReasonConfirmDialog } from "../../../shared/components/ReasonConfirmDialog";
import { StatusBadge } from "../../../shared/components/StatusBadge";
import { EmptyState, ErrorState, LoadingState, PageHeader } from "../../../shared/components/states";
import { OWNER_PERMISSIONS } from "../../../shared/constants/permissions";
import { useAuth } from "../../../app/providers/AuthContext";
import { ownerGetList, ownerPostItem, useOwnedBusinesses } from "../api/ownerClient";
import type {
  OwnerBusinessSpecialWorkingHourListItem,
  OwnerTimeOffListItem,
} from "../types";
import {
  approvalStatusLabel,
  formatDateOnly,
  formatDateTime,
  shortId,
  timeOffStatusLabel,
} from "../types";

/**
 * Onaylar: izin talepleri ve özel çalışma saati talepleri tek ekranda iki
 * sekme halinde toplanır. Onay/ret gerekçe diyaloguyla yapılır; nihai işlem
 * kuralları SUNUCUDA uygulanır (durum geçişleri handler/domain katmanında).
 */

type ApprovalsTab = "timeoffs" | "specialhours";
type PendingDecision = { kind: "timeoff" | "specialHour"; id: string; employeeId?: string; action: "approve" | "reject" } | null;
type Feedback = { severity: "success" | "error"; message: string } | null;

const TIME_OFF_APPROVE_IMPACT =
  "İzin isteğini onaylamak çalışanın ilgili günlerde yeni randevu almasını engeller. Gerekçeniz kayda geçer.";
const TIME_OFF_REJECT_IMPACT =
  "İzin isteğini reddetmek isteği kapatır; çalışan ilgili günlerde randevu almaya devam eder. Gerekçeniz kayda geçer.";
const SPECIAL_HOUR_APPROVE_IMPACT =
  "Özel çalışma saatini onaylamak kaydı müsaitlik hesabına dahil eder. Gerekçeniz kayda geçer.";
const SPECIAL_HOUR_REJECT_IMPACT =
  "Özel çalışma saatini reddetmek kaydı devre dışı bırakır. Gerekçeniz kayda geçer.";

function toErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof ApiError) return error.userMessage;
  if (error instanceof Error) return error.message;
  return fallback;
}

/** "HH:mm:ss" TimeSpan metnini "HH:mm" biçimine indirger. */
function formatTimeSpan(value?: string | null): string {
  if (!value) return "-";
  const parts = value.split(":");
  if (parts.length < 2) return value;
  return `${parts[0].padStart(2, "0")}:${parts[1].padStart(2, "0")}`;
}

function GuidText({ value }: { value: string }) {
  return (
    <Typography variant="body2" component="span" title={value}>
      {shortId(value)}
    </Typography>
  );
}

export function OwnerApprovalsPage() {
  const queryClient = useQueryClient();
  const { has_permission } = useAuth();
  const canDecide = has_permission(OWNER_PERMISSIONS.approvals);

  const businessesQuery = useOwnedBusinesses();
  const businesses = businessesQuery.data?.items ?? [];
  const [selectedId, setSelectedId] = useState("");
  const businessId = selectedId || businesses[0]?.id || "";

  const [tab, setTab] = useState<ApprovalsTab>("timeoffs");
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(50);
  const [pending, setPending] = useState<PendingDecision>(null);
  const [feedback, setFeedback] = useState<Feedback>(null);

  // Onay kuyruğu: yalnızca bekleyen izin talepleri (status=0).
  const timeOffsQuery = useQuery({
    queryKey: ["owner", "approvals", "timeoffs", businessId],
    queryFn: ({ signal }) =>
      ownerGetList<OwnerTimeOffListItem>(
        `/businesses/${businessId}/time-offs${toQueryString({ status: 0 })}`,
        signal,
      ),
    enabled: businessId !== "" && tab === "timeoffs",
  });

  // Özel saat ucu durum filtresi almaz; bekleyenler istemcide süzülür.
  const specialHoursQuery = useQuery({
    queryKey: ["owner", "approvals", "specialhours", businessId],
    queryFn: ({ signal }) =>
      ownerGetList<OwnerBusinessSpecialWorkingHourListItem>(
        `/businesses/${businessId}/special-working-hours`,
        signal,
      ),
    enabled: businessId !== "" && tab === "specialhours",
  });

  const pendingSpecialHours = (specialHoursQuery.data?.items ?? []).filter(
    (item) => item.status === 0,
  );

  const decideMutation = useMutation({
    mutationFn: ({ decision, reason }: { decision: NonNullable<PendingDecision>; reason: string }) => {
      if (decision.kind === "timeoff") {
        return ownerPostItem(
          `/businesses/${businessId}/time-offs/${decision.id}/${decision.action}`,
          { reason },
        );
      }

      return ownerPostItem(
        `/businesses/${businessId}/employees/${decision.employeeId}/special-working-hours/${decision.id}/${decision.action}`,
        { reason },
      );
    },
    onSuccess: (_data, variables) => {
      setPending(null);
      const isApprove = variables.decision.action === "approve";
      setFeedback({
        severity: "success",
        message: isApprove ? "Talep onaylandı." : "Talep reddedildi.",
      });
      void queryClient.invalidateQueries({ queryKey: ["owner", "approvals"] });
    },
    onError: (error: unknown) => {
      setFeedback({ severity: "error", message: toErrorMessage(error, "İşlem başarısız.") });
    },
  });

  const timeOffColumns: DataTableColumn<OwnerTimeOffListItem>[] = [
    {
      key: "employee",
      header: "Çalışan",
      render: (row) => <GuidText value={row.employeeId} />,
    },
    { key: "startDate", header: "Başlangıç", render: (row) => formatDateTime(row.startDate) },
    { key: "endDate", header: "Bitiş", render: (row) => formatDateTime(row.endDate) },
    { key: "reason", header: "Gerekçe", render: (row) => row.reason ?? "-" },
    {
      key: "status",
      header: "Durum",
      render: (row) => <StatusBadge status={timeOffStatusLabel(row.status)} />,
    },
  ];

  const specialHourColumns: DataTableColumn<OwnerBusinessSpecialWorkingHourListItem>[] = [
    { key: "employeeName", header: "Çalışan", render: (row) => row.employeeName },
    { key: "date", header: "Tarih", render: (row) => formatDateOnly(row.date) },
    {
      key: "hours",
      header: "Saatler",
      render: (row) =>
        row.isClosed ? (
          <Chip size="small" color="default" label="Kapalı" />
        ) : (
          `${formatTimeSpan(row.startTime)} - ${formatTimeSpan(row.endTime)}`
        ),
    },
    {
      key: "status",
      header: "Durum",
      render: (row) => <StatusBadge status={approvalStatusLabel(row.status)} />,
    },
  ];

  const onTabChange = (_event: SyntheticEvent, value: string): void => {
    setTab(value as ApprovalsTab);
    setPage(1);
  };

  const decisionImpact = (decision: NonNullable<PendingDecision>): string => {
    if (decision.kind === "timeoff") {
      return decision.action === "approve" ? TIME_OFF_APPROVE_IMPACT : TIME_OFF_REJECT_IMPACT;
    }
    return decision.action === "approve" ? SPECIAL_HOUR_APPROVE_IMPACT : SPECIAL_HOUR_REJECT_IMPACT;
  };

  if (businessesQuery.isLoading) return <LoadingState />;
  if (businessesQuery.isError) return <ErrorState error={businessesQuery.error} />;
  if (businesses.length === 0) {
    return (
      <Box>
        <PageHeader title="Onaylar" />
        <EmptyState label="Size ait işletme bulunamadı." />
      </Box>
    );
  }

  return (
    <Box>
      <PageHeader title="Onaylar" />
      <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
        Çalışanların izin ve özel çalışma saati talepleri burada toplanır.
      </Typography>

      <Stack
        direction={{ xs: "column", md: "row" }}
        spacing={2}
        sx={{ mb: 2, alignItems: { xs: "stretch", md: "center" }, flexWrap: "wrap" }}
      >
        <TextField
          select
          size="small"
          label="İşletme"
          value={businessId}
          onChange={(e) => setSelectedId(e.target.value)}
          disabled={businesses.length <= 1}
          sx={{ minWidth: 220 }}
        >
          {businesses.map((business) => (
            <MenuItem key={business.id} value={business.id}>
              {business.name}
            </MenuItem>
          ))}
        </TextField>
      </Stack>

      <Tabs value={tab} onChange={onTabChange} sx={{ borderBottom: 1, borderColor: "divider", mb: 2 }}>
        <Tab value="timeoffs" label="İzin Talepleri" />
        <Tab value="specialhours" label="Özel Çalışma Saati Talepleri" />
      </Tabs>

      {tab === "timeoffs" ? (
        <DataTable
          columns={timeOffColumns}
          rows={timeOffsQuery.data?.items}
          loading={timeOffsQuery.isLoading}
          error={timeOffsQuery.error}
          page={page}
          pageSize={pageSize}
          totalCount={timeOffsQuery.data?.pagination.totalCount ?? 0}
          onPageChange={(nextPage) => setPage(nextPage)}
          onPageSizeChange={(nextSize) => {
            setPageSize(nextSize);
            setPage(1);
          }}
          emptyLabel="Onay bekleyen izin talebi yok."
          ariaLabel="onay bekleyen izin talepleri tablosu"
          onRefresh={() => void timeOffsQuery.refetch()}
          rowActions={
            canDecide
              ? (row) => (
                  <Stack direction="row" spacing={1} sx={{ justifyContent: "flex-end" }}>
                    <Button
                      size="small"
                      color="success"
                      onClick={() =>
                        setPending({ kind: "timeoff", id: row.id, action: "approve" })
                      }
                    >
                      Onayla
                    </Button>
                    <Button
                      size="small"
                      color="error"
                      onClick={() =>
                        setPending({ kind: "timeoff", id: row.id, action: "reject" })
                      }
                    >
                      Reddet
                    </Button>
                  </Stack>
                )
              : undefined
          }
        />
      ) : (
        <DataTable
          columns={specialHourColumns}
          rows={pendingSpecialHours}
          loading={specialHoursQuery.isLoading}
          error={specialHoursQuery.error}
          page={page}
          pageSize={pageSize}
          totalCount={pendingSpecialHours.length}
          onPageChange={(nextPage) => setPage(nextPage)}
          onPageSizeChange={(nextSize) => {
            setPageSize(nextSize);
            setPage(1);
          }}
          emptyLabel="Onay bekleyen özel çalışma saati talebi yok."
          ariaLabel="onay bekleyen özel çalışma saati talepleri tablosu"
          onRefresh={() => void specialHoursQuery.refetch()}
          rowActions={
            canDecide
              ? (row) => (
                  <Stack direction="row" spacing={1} sx={{ justifyContent: "flex-end" }}>
                    <Button
                      size="small"
                      color="success"
                      onClick={() =>
                        setPending({
                          kind: "specialHour",
                          id: row.id,
                          employeeId: row.employeeId,
                          action: "approve",
                        })
                      }
                    >
                      Onayla
                    </Button>
                    <Button
                      size="small"
                      color="error"
                      onClick={() =>
                        setPending({
                          kind: "specialHour",
                          id: row.id,
                          employeeId: row.employeeId,
                          action: "reject",
                        })
                      }
                    >
                      Reddet
                    </Button>
                  </Stack>
                )
              : undefined
          }
        />
      )}

      <ReasonConfirmDialog
        open={pending !== null}
        title={pending?.action === "approve" ? "Talebi Onayla" : "Talebi Reddet"}
        impact={pending ? decisionImpact(pending) : ""}
        confirmLabel={pending?.action === "approve" ? "Onayla" : "Reddet"}
        busy={decideMutation.isPending}
        onCancel={() => setPending(null)}
        onConfirm={(reason) => {
          if (pending) decideMutation.mutate({ decision: pending, reason });
        }}
      />

      <Snackbar
        open={feedback !== null}
        autoHideDuration={5000}
        onClose={() => setFeedback(null)}
        anchorOrigin={{ vertical: "bottom", horizontal: "right" }}
      >
        {feedback !== null ? (
          <Alert severity={feedback.severity} variant="filled" onClose={() => setFeedback(null)}>
            {feedback.message}
          </Alert>
        ) : undefined}
      </Snackbar>
    </Box>
  );
}
