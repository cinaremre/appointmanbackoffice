import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  FormControlLabel,
  Grid,
  MenuItem,
  Snackbar,
  Stack,
  Switch,
  TextField,
  Typography,
} from "@mui/material";
import { ApiError, getItem, putItem } from "../../../shared/api/client";
import { ErrorState, LoadingState, PageHeader } from "../../../shared/components/states";
import { PERMISSIONS } from "../../../shared/constants/permissions";
import { useAuth } from "../../../app/providers/AuthContext";
import type {
  AppUpdatePlatform,
  AppUpdatePolicy,
  UpsertAppUpdatePolicyPayload,
} from "../types";
import { APP_UPDATE_PLATFORMS } from "../types";

type Feedback = { severity: "success" | "error"; message: string } | null;

const EMPTY_FORM: UpsertAppUpdatePolicyPayload = {
  minVersion: "",
  latestVersion: "",
  storeUrl: "",
  forceMessage: "",
  optionalMessage: "",
  isActive: true,
};

function toErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof ApiError) return error.userMessage;
  if (error instanceof Error) return error.message;
  return fallback;
}

/**
 * Mobil uygulama sürüm kuralları sayfası. Platform seçilir (Android/iOS);
 * min/latest sürüm, mağaza bağlantısı, mesajlar ve aktiflik kaydedilir.
 * Değişiklikler uygulama yayını gerektirmeden public update-check ucuna yansır.
 */
export function AppUpdatePage() {
  const queryClient = useQueryClient();
  const { has_permission } = useAuth();
  const canManage = has_permission(PERMISSIONS.appUpdateManage);

  const [platform, setPlatform] = useState<AppUpdatePlatform>("android");
  const [form, setForm] = useState<UpsertAppUpdatePolicyPayload>(EMPTY_FORM);
  const [feedback, setFeedback] = useState<Feedback>(null);

  const policiesQuery = useQuery({
    queryKey: ["app-update-policies"],
    queryFn: ({ signal }) => getItem<AppUpdatePolicy[]>("/app-update-policies", signal),
  });

  // Seçili platformun kaydı varsa form alanlarıyla eşitlenir; yoksa boş form.
  useEffect(() => {
    const existing = (policiesQuery.data ?? []).find((item) => item.platform === platform);
    setForm(
      existing
        ? {
            minVersion: existing.minVersion,
            latestVersion: existing.latestVersion,
            storeUrl: existing.storeUrl,
            forceMessage: existing.forceMessage,
            optionalMessage: existing.optionalMessage,
            isActive: existing.isActive,
          }
        : EMPTY_FORM,
    );
  }, [policiesQuery.data, platform]);

  const saveMutation = useMutation({
    mutationFn: (payload: UpsertAppUpdatePolicyPayload) =>
      putItem<AppUpdatePolicy>(`/app-update-policies/${platform}`, payload),
    onSuccess: () => {
      setFeedback({
        severity: "success",
        message: "Uygulama güncelleme kuralı kaydedildi.",
      });
      void queryClient.invalidateQueries({ queryKey: ["app-update-policies"] });
    },
    onError: (error: unknown) => {
      setFeedback({
        severity: "error",
        message: toErrorMessage(error, "Kural kaydedilemedi."),
      });
    },
  });

  const updateField = <K extends keyof UpsertAppUpdatePolicyPayload>(
    field: K,
    value: UpsertAppUpdatePolicyPayload[K],
  ) => {
    setForm((current) => ({ ...current, [field]: value }));
  };

  const handleSave = () => {
    saveMutation.mutate({
      ...form,
      minVersion: form.minVersion.trim(),
      latestVersion: form.latestVersion.trim(),
      storeUrl: form.storeUrl.trim(),
      forceMessage: form.forceMessage.trim(),
      optionalMessage: form.optionalMessage.trim(),
    });
  };

  return (
    <Box>
      <PageHeader title="Uygulama Güncelleme" />
      <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
        iOS ve Android için zorunlu/isteğe bağlı güncelleme kurallarını yönetin.
      </Typography>

      {policiesQuery.isLoading ? (
        <LoadingState />
      ) : policiesQuery.isError ? (
        <ErrorState
          error={policiesQuery.error}
          hint="Kurallar yüklenemedi. Lütfen sayfayı yenileyin."
        />
      ) : (
        <Card>
          <CardContent>
            <Stack spacing={3}>
              <Grid container spacing={2}>
                <Grid size={{ xs: 12, md: 4 }}>
                  <TextField
                    select
                    fullWidth
                    label="Platform"
                    value={platform}
                    onChange={(event) => setPlatform(event.target.value as AppUpdatePlatform)}
                  >
                    {APP_UPDATE_PLATFORMS.map((item) => (
                      <MenuItem key={item.value} value={item.value}>
                        {item.label}
                      </MenuItem>
                    ))}
                  </TextField>
                </Grid>
                <Grid size={{ xs: 12, md: 8 }}>
                  <FormControlLabel
                    control={
                      <Switch
                        checked={form.isActive}
                        onChange={(event) => updateField("isActive", event.target.checked)}
                        disabled={!canManage}
                      />
                    }
                    label="Kural aktif"
                  />
                  <Typography variant="body2" color="text.secondary">
                    Pasif kuralda istemciler her zaman "none" cevabı alır.
                  </Typography>
                </Grid>
              </Grid>

              <Grid container spacing={2}>
                <Grid size={{ xs: 12, md: 6 }}>
                  <TextField
                    fullWidth
                    label="Minimum sürüm (MinVersion)"
                    placeholder="2.0.0"
                    helperText="Bu sürümün altındaki istemciler zorunlu güncelleme alır."
                    value={form.minVersion}
                    onChange={(event) => updateField("minVersion", event.target.value)}
                    disabled={!canManage}
                  />
                </Grid>
                <Grid size={{ xs: 12, md: 6 }}>
                  <TextField
                    fullWidth
                    label="En güncel sürüm (LatestVersion)"
                    placeholder="2.1.0"
                    helperText="Üç parçalı x.y.z biçiminde; min sürümden küçük olamaz."
                    value={form.latestVersion}
                    onChange={(event) => updateField("latestVersion", event.target.value)}
                    disabled={!canManage}
                  />
                </Grid>
                <Grid size={{ xs: 12 }}>
                  <TextField
                    fullWidth
                    label="Mağaza bağlantısı (StoreUrl)"
                    placeholder="https://play.google.com/store/apps/details?id=..."
                    helperText="Zorunlu; http/https ile başlayan geçerli bir adres."
                    value={form.storeUrl}
                    onChange={(event) => updateField("storeUrl", event.target.value)}
                    disabled={!canManage}
                  />
                </Grid>
                <Grid size={{ xs: 12, md: 6 }}>
                  <TextField
                    fullWidth
                    multiline
                    minRows={3}
                    label="Zorunlu güncelleme mesajı"
                    helperText="Sürüm min sürümün altındaysa gösterilir."
                    value={form.forceMessage}
                    onChange={(event) => updateField("forceMessage", event.target.value)}
                    disabled={!canManage}
                  />
                </Grid>
                <Grid size={{ xs: 12, md: 6 }}>
                  <TextField
                    fullWidth
                    multiline
                    minRows={3}
                    label="İsteğe bağlı güncelleme mesajı"
                    helperText="Sürüm min ile latest arasındaysa gösterilir."
                    value={form.optionalMessage}
                    onChange={(event) => updateField("optionalMessage", event.target.value)}
                    disabled={!canManage}
                  />
                </Grid>
              </Grid>

              {!canManage && (
                <Alert severity="info">
                  Bu kuralı görüntüleyebilirsiniz ancak değiştirmek için yetkiniz yok.
                </Alert>
              )}

              <Box>
                <Button
                  variant="contained"
                  onClick={handleSave}
                  disabled={!canManage || saveMutation.isPending}
                >
                  {saveMutation.isPending ? "Kaydediliyor..." : "Kaydet"}
                </Button>
              </Box>
            </Stack>
          </CardContent>
        </Card>
      )}

      <Snackbar
        open={feedback !== null}
        autoHideDuration={4000}
        onClose={() => setFeedback(null)}
        anchorOrigin={{ vertical: "bottom", horizontal: "right" }}
      >
        {feedback ? (
          <Alert severity={feedback.severity} onClose={() => setFeedback(null)}>
            {feedback.message}
          </Alert>
        ) : undefined}
      </Snackbar>
    </Box>
  );
}
