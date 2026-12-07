import { useMemo, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import {
  Badge,
  Box,
  Chip,
  Divider,
  IconButton,
  MenuItem,
  Paper,
  Skeleton,
  Stack,
  TextField,
  Tooltip,
  Typography,
} from "@mui/material";
import { alpha, useTheme } from "@mui/material/styles";
import ChevronLeftIcon from "@mui/icons-material/ChevronLeft";
import ChevronRightIcon from "@mui/icons-material/ChevronRight";
import TodayIcon from "@mui/icons-material/Today";
import { toQueryString } from "../../../shared/api/types";
import { EmptyState, ErrorState, PageHeader } from "../../../shared/components/states";
import { ownerGetList, useOwnedBusinesses } from "../api/ownerClient";
import type { OwnerBusinessSpecialWorkingHourListItem } from "../types";
import { approvalStatusLabel, formatDateOnly } from "../types";

/**
 * Özel çalışma takvimi: ay görünümünde tam sayfa ızgara takvim ve sağda
 * sabit detay sütunu. Takvimde özel çalışması olan günler rozet ve renkle
 * vurgulanır; bir güne tıklandığında o günün çalışanları ve saatleri listelenir.
 *
 * Yeni takvim kütüphanesi EKLENMEZ; MUI bileşenleri + CSS grid kullanılır.
 */

const WEEKDAY_LABELS = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"] as const;

type StatusFilter = "all" | "pending" | "approved" | "rejected";

const STATUS_FILTER_OPTIONS: ReadonlyArray<{ value: StatusFilter; label: string }> = [
  { value: "all", label: "Tümü" },
  { value: "pending", label: "Beklemede" },
  { value: "approved", label: "Onaylandı" },
  { value: "rejected", label: "Reddedildi" },
];

/** YYYY-MM-DD anahtarı (yerel tarih; UTC kaydırması yapılmaz). */
function toDateKey(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

/** "HH:mm:ss" TimeSpan metnini "HH:mm" biçimine indirger. */
function formatTimeSpan(value?: string | null): string {
  if (!value) return "-";
  const parts = value.split(":");
  if (parts.length < 2) return value;
  return `${parts[0].padStart(2, "0")}:${parts[1].padStart(2, "0")}`;
}

function matchesFilter(status: number, filter: StatusFilter): boolean {
  if (filter === "all") return true;
  if (filter === "pending") return status === 0;
  if (filter === "approved") return status === 1;
  return status === 2;
}

interface CalendarCell {
  key: string;
  date: Date | null;
  isToday: boolean;
}

export function OwnerSpecialWorkingHoursPage() {
  const theme = useTheme();
  const businessesQuery = useOwnedBusinesses();
  const businesses = businessesQuery.data?.items ?? [];
  const [selectedBusinessId, setSelectedBusinessId] = useState("");
  const businessId = selectedBusinessId || businesses[0]?.id || "";

  const today = new Date();
  const [monthCursor, setMonthCursor] = useState(
    () => new Date(today.getFullYear(), today.getMonth(), 1),
  );
  const [selectedDayKey, setSelectedDayKey] = useState<string | null>(null);
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("all");

  const monthStart = new Date(monthCursor.getFullYear(), monthCursor.getMonth(), 1);
  const monthEnd = new Date(monthCursor.getFullYear(), monthCursor.getMonth() + 1, 0);

  const queryRange = {
    startDate: toDateKey(monthStart),
    endDate: toDateKey(monthEnd),
  };

  const specialHoursQuery = useQuery({
    queryKey: ["owner", "special-hours-calendar", businessId, queryRange.startDate, queryRange.endDate],
    queryFn: ({ signal }) =>
      ownerGetList<OwnerBusinessSpecialWorkingHourListItem>(
        `/businesses/${businessId}/special-working-hours${toQueryString(queryRange)}`,
        signal,
      ),
    enabled: businessId !== "",
  });

  // Gun bazinda gruplama: secili ay icin tek gecis.
  const byDay = useMemo(() => {
    const map = new Map<string, OwnerBusinessSpecialWorkingHourListItem[]>();
    for (const item of specialHoursQuery.data?.items ?? []) {
      if (!matchesFilter(item.status, statusFilter)) continue;
      const key = item.date.slice(0, 10);
      const bucket = map.get(key);
      if (bucket) bucket.push(item);
      else map.set(key, [item]);
    }
    return map;
  }, [specialHoursQuery.data, statusFilter]);

  // 7 sutunlu izgara: ayin ilk gunu Pazartesi tabanli kaydirilir.
  const cells = useMemo<CalendarCell[]>(() => {
    const leadingBlanks = (monthStart.getDay() + 6) % 7;
    const daysInMonth = monthEnd.getDate();
    const todayKey = toDateKey(new Date());
    const result: CalendarCell[] = [];

    for (let i = 0; i < leadingBlanks; i += 1) {
      result.push({ key: `blank-${i}`, date: null, isToday: false });
    }

    for (let day = 1; day <= daysInMonth; day += 1) {
      const date = new Date(monthCursor.getFullYear(), monthCursor.getMonth(), day);
      const key = toDateKey(date);
      result.push({ key, date, isToday: key === todayKey });
    }

    return result;
  }, [monthCursor, monthStart, monthEnd]);

  const selectedItems = selectedDayKey ? (byDay.get(selectedDayKey) ?? []) : [];

  const shiftMonth = (delta: number): void => {
    setMonthCursor(
      new Date(monthCursor.getFullYear(), monthCursor.getMonth() + delta, 1),
    );
    setSelectedDayKey(null);
  };

  const goToday = (): void => {
    const now = new Date();
    setMonthCursor(new Date(now.getFullYear(), now.getMonth(), 1));
    setSelectedDayKey(toDateKey(now));
  };

  const monthLabel = monthCursor.toLocaleDateString("tr-TR", {
    month: "long",
    year: "numeric",
  });

  if (businessesQuery.isLoading) {
    return (
      <Box>
        <PageHeader title="Özel Çalışma Takvimi" />
        <Skeleton variant="rounded" height={520} />
      </Box>
    );
  }

  if (businessesQuery.isError) return <ErrorState error={businessesQuery.error} />;

  if (businesses.length === 0) {
    return (
      <Box>
        <PageHeader title="Özel Çalışma Takvimi" />
        <EmptyState label="Size ait işletme bulunamadı." />
      </Box>
    );
  }

  return (
    <Box>
      <PageHeader title="Özel Çalışma Takvimi" />
      <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
        Takvimde bir güne tıklayarak o gün özel çalışması olan çalışanları görüntüleyin.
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
          onChange={(e) => setSelectedBusinessId(e.target.value)}
          disabled={businesses.length <= 1}
          sx={{ minWidth: 220 }}
        >
          {businesses.map((business) => (
            <MenuItem key={business.id} value={business.id}>
              {business.name}
            </MenuItem>
          ))}
        </TextField>

        <TextField
          select
          size="small"
          label="Durum"
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as StatusFilter);
            setSelectedDayKey(null);
          }}
          sx={{ minWidth: 160 }}
        >
          {STATUS_FILTER_OPTIONS.map((option) => (
            <MenuItem key={option.value} value={option.value}>
              {option.label}
            </MenuItem>
          ))}
        </TextField>

        <Stack direction="row" spacing={1} sx={{ alignItems: "center" }}>
          <IconButton onClick={() => shiftMonth(-1)} aria-label="önceki ay">
            <ChevronLeftIcon />
          </IconButton>
          <Typography variant="subtitle1" sx={{ minWidth: 150, textAlign: "center", textTransform: "capitalize" }}>
            {monthLabel}
          </Typography>
          <IconButton onClick={() => shiftMonth(1)} aria-label="sonraki ay">
            <ChevronRightIcon />
          </IconButton>
          <Tooltip title="Bugüne git">
            <IconButton onClick={goToday} aria-label="bugüne git">
              <TodayIcon />
            </IconButton>
          </Tooltip>
        </Stack>
      </Stack>

      <Box
        sx={{
          display: "grid",
          // Sol: tam yukseklik takvim; sag: sabit genislikte detay sutunu.
          gridTemplateColumns: { xs: "1fr", lg: "1fr 360px" },
          gap: 2,
          alignItems: "start",
        }}
      >
        <Paper variant="outlined" sx={{ p: { xs: 1, sm: 2 } }}>
          {specialHoursQuery.isError ? (
            <ErrorState error={specialHoursQuery.error} />
          ) : (
            <>
              <Box
                sx={{
                  display: "grid",
                  gridTemplateColumns: "repeat(7, 1fr)",
                  gap: 0.5,
                  mb: 1,
                }}
              >
                {WEEKDAY_LABELS.map((label) => (
                  <Typography
                    key={label}
                    variant="caption"
                    color="text.secondary"
                    sx={{ textAlign: "center", fontWeight: 600 }}
                  >
                    {label}
                  </Typography>
                ))}
              </Box>

              <Box
                sx={{
                  display: "grid",
                  gridTemplateColumns: "repeat(7, 1fr)",
                  gap: 0.5,
                }}
              >
                {cells.map((cell) => {
                  if (!cell.date) {
                    return <Box key={cell.key} sx={{ minHeight: { xs: 56, sm: 84 } }} />;
                  }

                  const items = byDay.get(cell.key) ?? [];
                  const hasItems = items.length > 0;
                  const isSelected = selectedDayKey === cell.key;
                  const hasPending = items.some((item) => item.status === 0);

                  return (
                    <Box
                      key={cell.key}
                      role="button"
                      tabIndex={0}
                      aria-label={`${formatDateOnly(cell.date.toISOString())}, ${items.length} özel çalışma`}
                      aria-pressed={isSelected}
                      onClick={() => setSelectedDayKey(cell.key)}
                      onKeyDown={(event) => {
                        if (event.key === "Enter" || event.key === " ") {
                          event.preventDefault();
                          setSelectedDayKey(cell.key);
                        }
                      }}
                      sx={{
                        minHeight: { xs: 56, sm: 84 },
                        p: 0.75,
                        borderRadius: 1,
                        border: 1,
                        borderColor: isSelected
                          ? "primary.main"
                          : cell.isToday
                            ? "primary.light"
                            : "divider",
                        // Ozel calismasi olan gunler renklendirilir; bekleyen
                        // kayit varsa vurgu tonu biraz daha belirgin olur.
                        bgcolor: hasItems
                          ? alpha(
                              hasPending ? theme.palette.warning.main : theme.palette.primary.main,
                              0.12,
                            )
                          : "transparent",
                        cursor: "pointer",
                        transition: "background-color .15s, border-color .15s",
                        "&:hover": { bgcolor: alpha(theme.palette.primary.main, 0.08) },
                        display: "flex",
                        flexDirection: "column",
                        gap: 0.5,
                      }}
                    >
                      <Stack direction="row" sx={{ alignItems: "center", justifyContent: "space-between" }}>
                        <Typography
                          variant="body2"
                          sx={{
                            fontWeight: cell.isToday || isSelected ? 700 : 500,
                            color: cell.isToday ? "primary.main" : "text.primary",
                          }}
                        >
                          {cell.date.getDate()}
                        </Typography>
                        {hasItems ? (
                          <Badge
                            badgeContent={items.length}
                            color={hasPending ? "warning" : "primary"}
                            sx={{ mr: 1.25 }}
                          />
                        ) : null}
                      </Stack>
                    </Box>
                  );
                })}
              </Box>

              {specialHoursQuery.isLoading ? (
                <Skeleton variant="text" sx={{ mt: 2 }} />
              ) : null}
            </>
          )}
        </Paper>

        <Paper
          variant="outlined"
          sx={{
            p: 2,
            // Masaustunde takvimin yaninda sabit kalir; uzun listelerde kaydirmaz.
            position: { lg: "sticky" },
            top: { lg: 88 },
          }}
        >
          <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>
            {selectedDayKey ? formatDateOnly(selectedDayKey) : "Gün Seçin"}
          </Typography>
          <Divider sx={{ my: 1.5 }} />

          {selectedDayKey === null ? (
            <Typography variant="body2" color="text.secondary">
              Detayları görmek için takvimden bir gün seçin.
            </Typography>
          ) : selectedItems.length === 0 ? (
            <Typography variant="body2" color="text.secondary">
              Bu günde özel çalışması olan çalışan yok.
            </Typography>
          ) : (
            <Stack spacing={1.5} divider={<Divider flexItem />}>
              {selectedItems.map((item) => (
                <Box key={item.id}>
                  <Stack direction="row" sx={{ alignItems: "center", justifyContent: "space-between", gap: 1 }}>
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>
                      {item.employeeName}
                    </Typography>
                    <Chip
                      size="small"
                      label={approvalStatusLabel(item.status)}
                      color={item.status === 0 ? "warning" : item.status === 1 ? "success" : "default"}
                      variant={item.status === 1 ? "filled" : "outlined"}
                    />
                  </Stack>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    {item.isClosed
                      ? "Kapalı"
                      : `${formatTimeSpan(item.startTime)} - ${formatTimeSpan(item.endTime)}`}
                  </Typography>
                  {item.breakStartTime && item.breakEndTime ? (
                    <Typography variant="caption" color="text.secondary">
                      Mola: {formatTimeSpan(item.breakStartTime)} - {formatTimeSpan(item.breakEndTime)}
                    </Typography>
                  ) : null}
                </Box>
              ))}
            </Stack>
          )}
        </Paper>
      </Box>
    </Box>
  );
}
