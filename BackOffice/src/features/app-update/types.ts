export type AppUpdatePlatform = "ios" | "android";

export interface AppUpdatePolicy {
  id: string;
  platform: AppUpdatePlatform;
  minVersion: string;
  latestVersion: string;
  storeUrl: string;
  forceMessage: string;
  optionalMessage: string;
  isActive: boolean;
  updatedAt?: string | null;
}

export interface UpsertAppUpdatePolicyPayload {
  minVersion: string;
  latestVersion: string;
  storeUrl: string;
  forceMessage: string;
  optionalMessage: string;
  isActive: boolean;
}

export const APP_UPDATE_PLATFORMS: Array<{ value: AppUpdatePlatform; label: string }> = [
  { value: "android", label: "Android (Google Play)" },
  { value: "ios", label: "iOS (App Store)" },
];
