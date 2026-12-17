import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ownerGetItem, ownerRequest } from "../api/ownerClient";
export type Feature = {
  code: string;
  name: string;
  kind: number;
  canDisable: boolean;
  isEnabled: boolean;
  quota?: {
    included: number | null;
    used: number;
    remaining: number;
    periodEnd: string;
  };
};
export function useOwnerFeatures(id: string) {
  return useQuery({
    queryKey: ["owner", "addons", id, "features"],
    enabled: !!id,
    queryFn: ({ signal }) =>
      ownerGetItem<Feature[]>("/businesses/" + id + "/features", signal),
  });
}

type Mode = "POST" | "PUT" | "DELETE";
const path = (id: string, url: string) =>
  "/capacity/" + url + (url.includes("?") ? "&" : "?") + "businessId=" + id;
export function useData<T>(id: string, url: string, enabled = true) {
  return useQuery({
    queryKey: ["capacity", id, url],
    queryFn: ({ signal }) => ownerGetItem<T>(path(id, url), signal),
    enabled,
  });
}
export function useAction(id: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: async ({
      url,
      body,
      method = "POST",
    }: {
      url: string;
      body?: unknown;
      method?: Mode;
    }) => {
      const result = (
        await ownerRequest<{
          moved?: number;
          created?: string[];
          skipped?: {
            date: string;
            message: string;
            alternatives?: string[];
          }[];
        }>(path(id, url), { method, body })
      ).data;
      if (
        method === "PUT" &&
        url.startsWith("recurring-series/") &&
        Array.isArray(result)
      ) {
        const changes: {
          date: string;
          isSuccess: boolean;
          error?: { message?: string };
        }[] = result;
        return {
          moved: changes.filter((change) => change.isSuccess).length,
          skipped: changes
            .filter((change) => !change.isSuccess)
            .map((change) => ({
              date: change.date,
              message: change.error?.message ?? "Randevu taşınamadı.",
              alternatives: [] as string[],
            })),
          created: undefined,
        };
      }
      return result;
    },
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["capacity", id] });
      await client.invalidateQueries({ queryKey: ["owner"] });
    },
  });
}
export const names = (labels: Record<string, string>) =>
  Object.entries(labels).map(([id, name]) => ({ id, name }));
export const integer = (f: FormData, key: string) => Number(f.get(key));
export const instant = (f: FormData) =>
  new Date(String(f.get("date"))).toISOString();
