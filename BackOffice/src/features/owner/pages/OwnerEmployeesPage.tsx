import { useMemo, useState } from "react";
import type { SyntheticEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  Divider,
  FormControlLabel,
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
import { useAuth } from "../../../app/providers/AuthContext";
import { OWNER_PERMISSIONS } from "../../../shared/constants/permissions";
import {
  ownerGetList,
  ownerPostItem,
  ownerPutItem,
  useOwnedBusinesses,
} from "../api/ownerClient";
import type {
  OwnerCreateEmployeeRequest,
  OwnerEmployeeListItem,
  OwnerEmployeePermissionsRequest,
  OwnerTimeOffListItem,
  OwnerTimeOffRequest,
} from "../types";
import {
  TIME_OFF_STATUS_OPTIONS,
  TIME_OFF_TYPE_OPTIONS,
  activeText,
  formatDateTime,
  shortId,
  timeOffStatusLabel,
  timeOffTypeLabel,
} from "../types";

/**
 * Owner çalışanları: çalışan listeleme/ekleme, çalışan bazlı yetki matrisi,
 * izin listeleme/oluşturma/düzenleme/iptal ve onay/red akışı. Nihai yetki ve
 * durum kuralları SUNUCUDA uygulanır; bu ekran yalnızca yöneticiye gösterilir.
 */

type EmployeesTab = "employees" | "timeoffs";
type PendingDecision = { id: string; action: "approve" | "reject" } | null;
type Feedback = { severity: "success" | "error"; message: string } | null;
type LeaveMode = "create" | "edit";

const PERMISSION_FIELDS = [
  {
    key: "canListEmployees",
    label: "Çalışan listesini görüntüleme",
    hint: "Çalışan, işletmedeki diğer çalışanları listeleyebilir.",
  },
  {
    key: "canManageOwnWorkingHours",
    label: "Kendi çalışma saatlerini düzenleme",
    hint: "Yalnızca kendi haftalık çalışma saatlerini değiştirebilir.",
  },
  {
    key: "canManageOwnTimeOffs",
    label: "Kendi izin talebini oluşturma",
    hint: "Kendi adına izin talebi açabilir.",
  },
  {
    key: "canEditOwnLeaves",
    label: "Kendi izinlerini düzenleme",
    hint: "Onaylı iznini düzenlerse kayıt yeniden onaya düşer.",
  },
  {
    key: "canManageOwnSpecialWorkingHours",
    label: "Kendi özel çalışma saatlerini düzenleme",
    hint: "Tarihe özel çalışma saati tanımlayabilir.",
  },
  {
    key: "specialWorkingHourApprovalRequired",
    label: "Kendi özel saat değişikliği onaya düşsün",
    hint: "Çalışanın özel saat oluşturma/düzenlemesi yönetici onayı bekler.",
  },
  {
    key: "requireApprovalForOwnLeave",
    label: "Kendi izin talebi onaya düşsün",
    hint: "Çalışanın kendi adına oluşturduğu izin Pending başlar.",
  },
  {
    key: "canCreateEmployee",
    label: "Çalışan ekleme",
    hint: "Yeni çalışan kaydı oluşturma yetkisi.",
  },
  {
    key: "canCreateEmployeeAccount",
    label: "Çalışan hesabı oluşturma",
    hint: "Çalışan için giriş hesabı (e-posta + şifre) oluşturma yetkisi.",
  },
  {
    key: "canEditAllWorkingHours",
    label: "Tüm çalışanların saatlerini düzenleme",
    hint: "İşletmedeki her çalışanın haftalık saatlerini değiştirebilir.",
  },
  {
    key: "canAddLeaveForOthers",
    label: "Başka çalışan adına izin ekleme",
    hint: "Başka bir çalışan için izin kaydı oluşturabilir.",
  },
  {
    key: "canEditOthersLeaves",
    label: "Başka çalışanın izinlerini düzenleme",
    hint: "Başka çalışanın izin kayıtlarını değiştirebilir.",
  },
  {
    key: "canEditOthersSpecialHours",
    label: "Başka çalışanın özel saatlerini düzenleme",
    hint: "Başka çalışanın tarihe özel saatlerini değiştirebilir.",
  },
] as const;

type PermissionKey = (typeof PERMISSION_FIELDS)[number]["key"];
type PermissionDraft = Record<PermissionKey, boolean>;

interface CreateEmployeeForm {
  firstName: string;
  lastName: string;
  title: string;
  phoneNumber: string;
  email: string;
  createAccount: boolean;
  accountEmail: string;
  password: string;
}

interface LeaveForm {
  employeeId: string;
  startDate: string;
  endDate: string;
  isFullDay: boolean;
  type: string;
  reason: string;
}

const EMPTY_CREATE_FORM: CreateEmployeeForm = {
  firstName: "",
  lastName: "",
  title: "",
  phoneNumber: "+90",
  email: "",
  createAccount: false,
  accountEmail: "",
  password: "",
};

const APPROVE_IMPACT =
  "İzin isteğini onaylamak çalışanın ilgili günlerde yeni randevu almasını engeller. Gerekçeniz kayda geçer.";
const REJECT_IMPACT =
  "İzin isteğini reddetmek isteği kapatır; çalışan ilgili günlerde randevu almaya devam eder. Gerekçeniz kayda geçer.";

function toErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof ApiError) return error.userMessage;
  if (error instanceof Error) return error.message;
  return fallback;
}

function pad(value: number): string {
  return String(value).padStart(2, "0");
}

/** Date -> "YYYY-MM-DDTHH:mm" (yerel). */
function toLocalDateTimeInput(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(
    date.getHours(),
  )}:${pad(date.getMinutes())}`;
}

/** Sunucudan gelen ISO benzeri değeri saat kaydırmadan input değerine çevirir. */
function isoToLocalInput(iso?: string | null): string {
  if (!iso) return "";
  const clean = iso.replace(/Z$/i, "").split(".")[0];
  return clean.slice(0, 16);
}

function buildPermissionDraft(employee: OwnerEmployeeListItem): PermissionDraft {
  return PERMISSION_FIELDS.reduce((draft, field) => {
    draft[field.key] = employee[field.key];
    return draft;
  }, {} as PermissionDraft);
}

function newLeaveForm(employeeId = ""): LeaveForm {
  const start = new Date();
  start.setSeconds(0, 0);
  start.setMinutes(start.getMinutes() > 30 ? 60 : 30);
  const end = new Date(start);
  end.setHours(end.getHours() + 1);

  return {
    employeeId,
    startDate: toLocalDateTimeInput(start),
    endDate: toLocalDateTimeInput(end),
    isFullDay: false,
    type: "0",
    reason: "",
  };
}

function GuidText({ value }: { value: string }) {
  return (
    <Typography variant="body2" component="span" title={value}>
      {shortId(value)}
    </Typography>
  );
}

export function OwnerEmployeesPage() {
  const queryClient = useQueryClient();
  const { has_permission } = useAuth();
  const canDecide = has_permission(OWNER_PERMISSIONS.employees);

  const businessesQuery = useOwnedBusinesses();
  const businesses = businessesQuery.data?.items ?? [];
  const [selectedId, setSelectedId] = useState("");
  const businessId = selectedId || businesses[0]?.id || "";

  const [tab, setTab] = useState<EmployeesTab>("employees");
  const [statusParam, setStatusParam] = useState("");
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(50);
  const [pending, setPending] = useState<PendingDecision>(null);
  const [feedback, setFeedback] = useState<Feedback>(null);

  const [createOpen, setCreateOpen] = useState(false);
  const [createForm, setCreateForm] = useState<CreateEmployeeForm>(EMPTY_CREATE_FORM);

  const [permissionTarget, setPermissionTarget] = useState<OwnerEmployeeListItem | null>(null);
  const [permissionDraft, setPermissionDraft] = useState<PermissionDraft | null>(null);
  const [permissionReason, setPermissionReason] = useState("");

  const [leaveMode, setLeaveMode] = useState<LeaveMode>("create");
  const [editingTimeOffId, setEditingTimeOffId] = useState<string | null>(null);
  const [leaveForm, setLeaveForm] = useState<LeaveForm>(() => newLeaveForm());
  const [leaveOpen, setLeaveOpen] = useState(false);
  const [cancelTarget, setCancelTarget] = useState<OwnerTimeOffListItem | null>(null);

  const statusFilter = statusParam === "" ? undefined : Number(statusParam);

  // Çalışan listesi hem çalışanlar sekmesinde hem izin/izin ekleme
  // seçimlerinde kullanılır; bu nedenle sekmeye bağlı olmadan çekilir.
  const employeesQuery = useQuery({
    queryKey: ["owner", "employees", businessId],
    queryFn: ({ signal }) =>
      ownerGetList<OwnerEmployeeListItem>(`/businesses/${businessId}/employees`, signal),
    enabled: businessId !== "",
  });

  const employees = employeesQuery.data?.items ?? [];

  const timeOffsQuery = useQuery({
    queryKey: ["owner", "timeoffs", businessId, statusParam],
    queryFn: ({ signal }) =>
      ownerGetList<OwnerTimeOffListItem>(
        `/businesses/${businessId}/time-offs${toQueryString({ status: statusFilter })}`,
        signal,
      ),
    enabled: businessId !== "" && tab === "timeoffs",
  });

  const createEmployeeMutation = useMutation({
    mutationFn: (values: CreateEmployeeForm) => {
      const payload: OwnerCreateEmployeeRequest = {
        firstName: values.firstName.trim(),
        lastName: values.lastName.trim(),
        title: values.title.trim() || null,
        phoneNumber: values.phoneNumber.trim(),
        email: values.email.trim() || null,
        displayOrder: 0,
        createAccount: values.createAccount,
        accountEmail: values.createAccount ? values.accountEmail.trim() : null,
        password: values.createAccount ? values.password : null,
      };
      return ownerPostItem<string>(`/businesses/${businessId}/employees`, payload);
    },
    onSuccess: () => {
      setCreateOpen(false);
      setCreateForm(EMPTY_CREATE_FORM);
      setFeedback({ severity: "success", message: "Çalışan oluşturuldu." });
      void queryClient.invalidateQueries({ queryKey: ["owner", "employees"] });
    },
    onError: (error: unknown) => {
      setFeedback({ severity: "error", message: toErrorMessage(error, "Çalışan oluşturulamadı.") });
    },
  });

  const permissionMutation = useMutation({
    mutationFn: ({ employeeId, values }: { employeeId: string; values: OwnerEmployeePermissionsRequest }) =>
      ownerPutItem<string>(`/businesses/${businessId}/employees/${employeeId}/permissions`, values),
    onSuccess: () => {
      setPermissionTarget(null);
      setPermissionDraft(null);
      setPermissionReason("");
      setFeedback({ severity: "success", message: "Çalışan yetkileri güncellendi." });
      void queryClient.invalidateQueries({ queryKey: ["owner", "employees"] });
    },
    onError: (error: unknown) => {
      setFeedback({ severity: "error", message: toErrorMessage(error, "Yetkiler güncellenemedi.") });
    },
  });

  const leaveMutation = useMutation({
    mutationFn: ({
      mode,
      timeOffId,
      values,
    }: {
      mode: LeaveMode;
      timeOffId: string | null;
      values: OwnerTimeOffRequest & { employeeId: string };
    }) => {
      const path =
        mode === "create"
          ? `/businesses/${businessId}/employees/${values.employeeId}/time-offs`
          : `/businesses/${businessId}/employees/${values.employeeId}/time-offs/${timeOffId}`;
      const body: OwnerTimeOffRequest = {
        startDate: values.startDate,
        endDate: values.endDate,
        isFullDay: values.isFullDay,
        type: values.type,
        reason: values.reason?.trim() || null,
      };
      return mode === "create" ? ownerPostItem<string>(path, body) : ownerPutItem<string>(path, body);
    },
    onSuccess: (_data, variables) => {
      setLeaveOpen(false);
      setEditingTimeOffId(null);
      setFeedback({
        severity: "success",
        message: variables.mode === "create" ? "İzin oluşturuldu." : "İzin güncellendi.",
      });
      void queryClient.invalidateQueries({ queryKey: ["owner", "timeoffs"] });
      void queryClient.invalidateQueries({ queryKey: ["owner", "approvals"] });
    },
    onError: (error: unknown) => {
      setFeedback({ severity: "error", message: toErrorMessage(error, "İzin kaydedilemedi.") });
    },
  });

  const decideMutation = useMutation({
    mutationFn: ({ id, action, reason }: { id: string; action: "approve" | "reject"; reason: string }) =>
      ownerPostItem(`/businesses/${businessId}/time-offs/${id}/${action}`, { reason }),
    onSuccess: (_data, variables) => {
      setPending(null);
      setFeedback({
        severity: "success",
        message: variables.action === "approve" ? "İzin isteği onaylandı." : "İzin isteği reddedildi.",
      });
      void queryClient.invalidateQueries({ queryKey: ["owner", "timeoffs"] });
      void queryClient.invalidateQueries({ queryKey: ["owner", "approvals"] });
    },
    onError: (error: unknown) => {
      setFeedback({ severity: "error", message: toErrorMessage(error, "İşlem başarısız.") });
    },
  });

  const cancelMutation = useMutation({
    mutationFn: (target: OwnerTimeOffListItem) =>
      ownerPostItem(
        `/businesses/${businessId}/employees/${target.employeeId}/time-offs/${target.id}/cancel`,
      ),
    onSuccess: () => {
      setCancelTarget(null);
      setFeedback({ severity: "success", message: "İzin iptal edildi." });
      void queryClient.invalidateQueries({ queryKey: ["owner", "timeoffs"] });
      void queryClient.invalidateQueries({ queryKey: ["owner", "approvals"] });
    },
    onError: (error: unknown) => {
      setFeedback({ severity: "error", message: toErrorMessage(error, "İzin iptal edilemedi.") });
    },
  });

  const employeeColumns: DataTableColumn<OwnerEmployeeListItem>[] = useMemo(
    () => [
      {
        key: "name",
        header: "Ad Soyad",
        render: (row) => (
          <Stack spacing={0.25}>
            <Typography variant="body2" sx={{ fontWeight: 600 }}>
              {row.firstName} {row.lastName}
            </Typography>
            {row.title ? (
              <Typography variant="caption" color="text.secondary">
                {row.title}
              </Typography>
            ) : null}
          </Stack>
        ),
      },
      { key: "phoneNumber", header: "Telefon", render: (row) => row.phoneNumber },
      { key: "email", header: "E-posta", render: (row) => row.email ?? "-" },
      {
        key: "isActive",
        header: "Durum",
        render: (row) => <StatusBadge status={activeText(row.isActive)} />,
      },
      {
        key: "permissions",
        header: "Yetkiler",
        render: (row) => {
          const count = PERMISSION_FIELDS.filter((field) => row[field.key]).length;
          return `${count} açık yetki`;
        },
      },
    ],
    [],
  );

  const timeOffColumns: DataTableColumn<OwnerTimeOffListItem>[] = useMemo(
    () => [
      { key: "employee", header: "Çalışan", render: (row) => row.employeeName || <GuidText value={row.employeeId} /> },
      { key: "startDate", header: "Başlangıç", render: (row) => formatDateTime(row.startDate) },
      { key: "endDate", header: "Bitiş", render: (row) => formatDateTime(row.endDate) },
      { key: "type", header: "Tür", render: (row) => timeOffTypeLabel(row.type) },
      { key: "isFullDay", header: "Kapsam", render: (row) => (row.isFullDay ? "Tam gün" : "Saatlik") },
      { key: "reason", header: "Gerekçe", render: (row) => row.reason ?? "-" },
      {
        key: "status",
        header: "Durum",
        render: (row) => <StatusBadge status={timeOffStatusLabel(row.status)} />,
      },
    ],
    [],
  );

  const onTabChange = (_event: SyntheticEvent, value: string): void => {
    setTab(value as EmployeesTab);
    setPage(1);
  };

  const openPermissions = (employee: OwnerEmployeeListItem): void => {
    setPermissionTarget(employee);
    setPermissionDraft(buildPermissionDraft(employee));
    setPermissionReason("");
  };

  const openCreateLeave = (employeeId?: string): void => {
    setLeaveMode("create");
    setEditingTimeOffId(null);
    setLeaveForm(newLeaveForm(employeeId || employees[0]?.id || ""));
    setLeaveOpen(true);
  };

  const openEditLeave = (row: OwnerTimeOffListItem): void => {
    setLeaveMode("edit");
    setEditingTimeOffId(row.id);
    setLeaveForm({
      employeeId: row.employeeId,
      startDate: isoToLocalInput(row.startDate),
      endDate: isoToLocalInput(row.endDate),
      isFullDay: row.isFullDay,
      type: String(row.type),
      reason: row.reason ?? "",
    });
    setLeaveOpen(true);
  };

  const createValid =
    createForm.firstName.trim().length >= 2 &&
    createForm.lastName.trim().length >= 2 &&
    createForm.phoneNumber.trim().length > 0 &&
    (!createForm.createAccount ||
      (createForm.accountEmail.trim().length > 0 && createForm.password.length >= 6));

  const leaveValid =
    leaveForm.employeeId !== "" &&
    leaveForm.startDate !== "" &&
    leaveForm.endDate !== "" &&
    leaveForm.startDate < leaveForm.endDate;

  if (businessesQuery.isLoading) return <LoadingState />;
  if (businessesQuery.isError) return <ErrorState error={businessesQuery.error} />;
  if (businesses.length === 0) {
    return (
      <Box>
        <PageHeader title="Çalışanlar" />
        <EmptyState label="Size ait işletme bulunamadı." />
      </Box>
    );
  }

  return (
    <Box>
      <PageHeader
        title="Çalışanlar"
        actions={
          canDecide ? (
            tab === "employees" ? (
              <Button variant="contained" onClick={() => setCreateOpen(true)}>
                Yeni Çalışan
              </Button>
            ) : (
              <Button variant="contained" onClick={() => openCreateLeave()}>
                İzin Ekle
              </Button>
            )
          ) : undefined
        }
      />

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
        <Tab value="employees" label="Çalışanlar" />
        <Tab value="timeoffs" label="İzin İstekleri" />
      </Tabs>

      {tab === "employees" ? (
        <DataTable
          columns={employeeColumns}
          rows={employeesQuery.data?.items}
          loading={employeesQuery.isLoading}
          error={employeesQuery.error}
          page={page}
          pageSize={pageSize}
          totalCount={employeesQuery.data?.pagination.totalCount ?? 0}
          onPageChange={(nextPage) => setPage(nextPage)}
          onPageSizeChange={(nextSize) => {
            setPageSize(nextSize);
            setPage(1);
          }}
          emptyLabel="Çalışan bulunamadı."
          ariaLabel="işletme çalışanları tablosu"
          onRefresh={() => void employeesQuery.refetch()}
          rowActions={
            canDecide
              ? (row) => (
                  <Stack direction="row" spacing={1} sx={{ justifyContent: "flex-end" }}>
                    <Button size="small" onClick={() => openPermissions(row)}>
                      Yetkiler
                    </Button>
                    <Button size="small" onClick={() => openCreateLeave(row.id)}>
                      İzin Ekle
                    </Button>
                  </Stack>
                )
              : undefined
          }
        />
      ) : (
        <>
          <Stack direction="row" spacing={2} sx={{ mb: 2, alignItems: "center", flexWrap: "wrap" }}>
            <TextField
              select
              size="small"
              label="Durum"
              value={statusParam}
              onChange={(e) => {
                setStatusParam(e.target.value);
                setPage(1);
              }}
              sx={{ minWidth: 160 }}
            >
              {TIME_OFF_STATUS_OPTIONS.map((option) => (
                <MenuItem key={option.value} value={option.value}>
                  {option.label}
                </MenuItem>
              ))}
            </TextField>
          </Stack>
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
            emptyLabel="İzin isteği bulunamadı."
            ariaLabel="izin istekleri tablosu"
            onRefresh={() => void timeOffsQuery.refetch()}
            rowActions={
              canDecide
                ? (row) => {
                    const actions = [];
                    if (row.status === 0) {
                      actions.push(
                        <Button
                          key="approve"
                          size="small"
                          color="success"
                          onClick={() => setPending({ id: row.id, action: "approve" })}
                        >
                          Onayla
                        </Button>,
                        <Button
                          key="reject"
                          size="small"
                          color="error"
                          onClick={() => setPending({ id: row.id, action: "reject" })}
                        >
                          Reddet
                        </Button>,
                      );
                    }
                    if (row.status === 0 || row.status === 1) {
                      actions.push(
                        <Button key="edit" size="small" onClick={() => openEditLeave(row)}>
                          Düzenle
                        </Button>,
                        <Button key="cancel" size="small" color="warning" onClick={() => setCancelTarget(row)}>
                          İptal
                        </Button>,
                      );
                    }
                    return actions.length > 0 ? (
                      <Stack direction="row" spacing={1} sx={{ justifyContent: "flex-end", flexWrap: "wrap" }}>
                        {actions}
                      </Stack>
                    ) : null;
                  }
                : undefined
            }
          />
        </>
      )}

      {/* ===== YENİ ÇALIŞAN ===== */}
      <Dialog
        open={createOpen}
        onClose={createEmployeeMutation.isPending ? undefined : () => setCreateOpen(false)}
        maxWidth="sm"
        fullWidth
      >
        <DialogTitle>Yeni Çalışan</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Stack direction={{ xs: "column", sm: "row" }} spacing={2}>
              <TextField
                label="Ad"
                fullWidth
                required
                value={createForm.firstName}
                onChange={(e) => setCreateForm({ ...createForm, firstName: e.target.value })}
              />
              <TextField
                label="Soyad"
                fullWidth
                required
                value={createForm.lastName}
                onChange={(e) => setCreateForm({ ...createForm, lastName: e.target.value })}
              />
            </Stack>
            <TextField
              label="Unvan"
              fullWidth
              value={createForm.title}
              onChange={(e) => setCreateForm({ ...createForm, title: e.target.value })}
            />
            <Stack direction={{ xs: "column", sm: "row" }} spacing={2}>
              <TextField
                label="Telefon"
                fullWidth
                required
                value={createForm.phoneNumber}
                onChange={(e) => setCreateForm({ ...createForm, phoneNumber: e.target.value })}
                helperText="Örn. +905551112233"
              />
              <TextField
                label="E-posta"
                fullWidth
                type="email"
                value={createForm.email}
                onChange={(e) => setCreateForm({ ...createForm, email: e.target.value })}
              />
            </Stack>

            <Divider />

            <FormControlLabel
              control={
                <Checkbox
                  checked={createForm.createAccount}
                  onChange={(e) => setCreateForm({ ...createForm, createAccount: e.target.checked })}
                />
              }
              label="Çalışan için giriş hesabı oluştur"
            />
            {createForm.createAccount ? (
              <Stack spacing={2}>
                <TextField
                  label="Hesap e-postası"
                  fullWidth
                  required
                  type="email"
                  value={createForm.accountEmail}
                  onChange={(e) => setCreateForm({ ...createForm, accountEmail: e.target.value })}
                />
                <TextField
                  label="Şifre"
                  fullWidth
                  required
                  type="password"
                  value={createForm.password}
                  onChange={(e) => setCreateForm({ ...createForm, password: e.target.value })}
                  helperText="En az 6 karakter."
                />
              </Stack>
            ) : null}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)} disabled={createEmployeeMutation.isPending}>
            Vazgeç
          </Button>
          <Button
            variant="contained"
            disabled={createEmployeeMutation.isPending || !createValid}
            onClick={() => createEmployeeMutation.mutate(createForm)}
          >
            {createEmployeeMutation.isPending ? "Oluşturuluyor..." : "Oluştur"}
          </Button>
        </DialogActions>
      </Dialog>

      {/* ===== YETKİ MATRİSİ ===== */}
      <Dialog
        open={permissionTarget !== null && permissionDraft !== null}
        onClose={permissionMutation.isPending ? undefined : () => setPermissionTarget(null)}
        maxWidth="md"
        fullWidth
      >
        <DialogTitle>
          Yetkiler — {permissionTarget ? `${permissionTarget.firstName} ${permissionTarget.lastName}` : ""}
        </DialogTitle>
        <DialogContent>
          <DialogContentText sx={{ mb: 2 }}>
            İşletme yöneticisi tüm işlemleri koşulsuz yapar. Buradaki bayraklar çalışanın self-servis
            kapsamını belirler; değişiklikler denetim kaydına yazılır.
          </DialogContentText>
          <Stack spacing={0.5}>
            {PERMISSION_FIELDS.map((field) => (
              <Box key={field.key}>
                <FormControlLabel
                  control={
                    <Checkbox
                      checked={permissionDraft?.[field.key] ?? false}
                      onChange={(e) => {
                        if (!permissionDraft) return;
                        setPermissionDraft({ ...permissionDraft, [field.key]: e.target.checked });
                      }}
                    />
                  }
                  label={field.label}
                />
                <Typography variant="caption" color="text.secondary" sx={{ display: "block", ml: 4 }}>
                  {field.hint}
                </Typography>
              </Box>
            ))}
          </Stack>
          <TextField
            label="Gerekçe (opsiyonel)"
            fullWidth
            multiline
            minRows={2}
            value={permissionReason}
            onChange={(e) => setPermissionReason(e.target.value)}
            sx={{ mt: 2 }}
          />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setPermissionTarget(null)} disabled={permissionMutation.isPending}>
            Vazgeç
          </Button>
          <Button
            variant="contained"
            disabled={permissionMutation.isPending || permissionDraft === null}
            onClick={() => {
              if (!permissionTarget || !permissionDraft) return;
              permissionMutation.mutate({
                employeeId: permissionTarget.id,
                values: {
                  ...permissionDraft,
                  reason: permissionReason.trim() || null,
                },
              });
            }}
          >
            {permissionMutation.isPending ? "Kaydediliyor..." : "Yetkileri Kaydet"}
          </Button>
        </DialogActions>
      </Dialog>

      {/* ===== İZİN OLUŞTUR / DÜZENLE ===== */}
      <Dialog
        open={leaveOpen}
        onClose={leaveMutation.isPending ? undefined : () => setLeaveOpen(false)}
        maxWidth="sm"
        fullWidth
      >
        <DialogTitle>{leaveMode === "create" ? "İzin Ekle" : "İzni Düzenle"}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField
              select
              label="Çalışan"
              fullWidth
              value={leaveForm.employeeId}
              onChange={(e) => setLeaveForm({ ...leaveForm, employeeId: e.target.value })}
              disabled={leaveMode === "edit"}
            >
              {employees.map((employee) => (
                <MenuItem key={employee.id} value={employee.id}>
                  {employee.firstName} {employee.lastName}
                </MenuItem>
              ))}
            </TextField>
            <Stack direction={{ xs: "column", sm: "row" }} spacing={2}>
              <TextField
                label="Başlangıç"
                type="datetime-local"
                fullWidth
                value={leaveForm.startDate}
                onChange={(e) => setLeaveForm({ ...leaveForm, startDate: e.target.value })}
                slotProps={{ inputLabel: { shrink: true } }}
              />
              <TextField
                label="Bitiş"
                type="datetime-local"
                fullWidth
                value={leaveForm.endDate}
                onChange={(e) => setLeaveForm({ ...leaveForm, endDate: e.target.value })}
                slotProps={{ inputLabel: { shrink: true } }}
              />
            </Stack>
            <Stack direction={{ xs: "column", sm: "row" }} spacing={2} sx={{ alignItems: "center" }}>
              <TextField
                select
                label="İzin Türü"
                fullWidth
                value={leaveForm.type}
                onChange={(e) => setLeaveForm({ ...leaveForm, type: e.target.value })}
              >
                {TIME_OFF_TYPE_OPTIONS.map((option) => (
                  <MenuItem key={option.value} value={option.value}>
                    {option.label}
                  </MenuItem>
                ))}
              </TextField>
              <FormControlLabel
                control={
                  <Checkbox
                    checked={leaveForm.isFullDay}
                    onChange={(e) => setLeaveForm({ ...leaveForm, isFullDay: e.target.checked })}
                  />
                }
                label="Tam gün"
              />
            </Stack>
            <TextField
              label="Gerekçe"
              fullWidth
              multiline
              minRows={2}
              value={leaveForm.reason}
              onChange={(e) => setLeaveForm({ ...leaveForm, reason: e.target.value })}
            />
            <Typography variant="caption" color="text.secondary">
              Yöneticinin oluşturduğu izin doğrudan onaylıdır. Onaylı bir izni yönetici düzenlerse onaylı
              kalır.
            </Typography>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setLeaveOpen(false)} disabled={leaveMutation.isPending}>
            Vazgeç
          </Button>
          <Button
            variant="contained"
            disabled={leaveMutation.isPending || !leaveValid}
            onClick={() =>
              leaveMutation.mutate({
                mode: leaveMode,
                timeOffId: editingTimeOffId,
                values: {
                  employeeId: leaveForm.employeeId,
                  startDate: leaveForm.startDate,
                  endDate: leaveForm.endDate,
                  isFullDay: leaveForm.isFullDay,
                  type: Number(leaveForm.type),
                  reason: leaveForm.reason,
                },
              })
            }
          >
            {leaveMutation.isPending ? "Kaydediliyor..." : "Kaydet"}
          </Button>
        </DialogActions>
      </Dialog>

      {/* ===== İZİN İPTAL ONAYI ===== */}
      <Dialog
        open={cancelTarget !== null}
        onClose={cancelMutation.isPending ? undefined : () => setCancelTarget(null)}
        maxWidth="xs"
        fullWidth
      >
        <DialogTitle>İzni İptal Et</DialogTitle>
        <DialogContent>
          <DialogContentText>
            {cancelTarget
              ? `${cancelTarget.employeeName} için ${formatDateTime(cancelTarget.startDate)} tarihli izin iptal edilecek. Devam edilsin mi?`
              : ""}
          </DialogContentText>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCancelTarget(null)} disabled={cancelMutation.isPending}>
            Vazgeç
          </Button>
          <Button
            color="warning"
            variant="contained"
            disabled={cancelMutation.isPending}
            onClick={() => {
              if (cancelTarget) cancelMutation.mutate(cancelTarget);
            }}
          >
            {cancelMutation.isPending ? "İptal ediliyor..." : "İptal Et"}
          </Button>
        </DialogActions>
      </Dialog>

      <ReasonConfirmDialog
        open={pending !== null}
        title={pending?.action === "approve" ? "İzin İsteğini Onayla" : "İzin İsteğini Reddet"}
        impact={pending?.action === "approve" ? APPROVE_IMPACT : REJECT_IMPACT}
        confirmLabel={pending?.action === "approve" ? "Onayla" : "Reddet"}
        busy={decideMutation.isPending}
        onCancel={() => setPending(null)}
        onConfirm={(reason) => {
          if (pending) decideMutation.mutate({ id: pending.id, action: pending.action, reason });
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
