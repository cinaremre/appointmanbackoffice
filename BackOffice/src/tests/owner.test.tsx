import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ReactNode } from "react";
import { AuthProvider } from "../app/providers/AuthContext";
import { OwnerAppointmentsPage } from "../features/owner/pages/OwnerAppointmentsPage";
import { OwnerDashboardPage } from "../features/owner/pages/OwnerDashboardPage";
import { OwnerFinancePage } from "../features/owner/pages/OwnerFinancePage";

/**
 * Owner portal sayfa testleri. fetch mock URL farkındır: işletme listesi
 * uc'u 1 işletme döner (tek işletme otomatik seçilir), dashboard uc'u
 * BusinessDashboardDto + DailySalesSummaryDto şekilli gövde döndürür.
 * AuthProvider + QueryClientProvider + MemoryRouter sarmalayıcıları
 * gerçek sayfa ortamini taklit eder.
 */

const BUSINESSES = [
  {
    id: "b1",
    name: "Kuaför Merkez",
    description: "Saç ve sakal bakımı",
    isActive: true,
    rating: 4.2,
    totalReviews: 11,
    cityId: "c1",
    createdAt: "2026-01-02T09:00:00Z",
  },
];

const DASHBOARD = {
  dashboard: {
    businessId: "b1",
    date: "2026-11-22T00:00:00Z",
    bugunkiRandevular: 6,
    tamamlanan: 3,
    iptaller: 1,
    noShow: 1,
    dolulukOrani: 0.55,
  },
  summary: {
    date: "2026-11-22T00:00:00Z",
    businessId: "b1",
    salesCount: 3,
    totalSales: 1500,
    cashCollected: 900,
    cardCollected: 600,
    totalExpenses: 200,
    outstandingReceivables: 50,
    isCashOpen: true,
  },
};

/** Başarılı liste cevabı: { data, pagination } envelope'u. */
function okEnvelope(data: unknown) {
  return {
    ok: true,
    status: 200,
    json: async () => ({
      data,
      pagination: {
        page: 1,
        pageSize: 50,
        totalCount: Array.isArray(data) ? data.length : 0,
        totalPages: 1,
        hasMore: false,
      },
    }),
  } as unknown as Response;
}

/** sessionStorage'a fake owner oturumu yazar (role: BusinessOwner). */
function fakeAuth() {
  sessionStorage.setItem(
    "backoffice.auth",
    JSON.stringify({
      token: "test-token",
      userId: "owner-1",
      email: "owner@example.com",
      role: "BusinessOwner",
    }),
  );
  sessionStorage.setItem("backoffice.token", "test-token");
}

/** URL'e göre cevap döndüren fetch mock (owner çağrıları tam yol ister). */
function routeMock(handler: (url: string) => unknown) {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (input: RequestInfo | URL) => okEnvelope(handler(String(input)))),
  );
}

function renderPage(page: ReactNode) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <MemoryRouter>{page}</MemoryRouter>
      </AuthProvider>
    </QueryClientProvider>,
  );
}

beforeEach(() => {
  fakeAuth();
});

afterEach(() => {
  sessionStorage.clear();
  vi.unstubAllGlobals();
});

describe("OwnerDashboardPage", () => {
  it("tek işletme otomatik seçilir ve günlük KPI başlıkları görünür", async () => {
    routeMock((url) => (url.includes("/dashboard") ? DASHBOARD : BUSINESSES));

    renderPage(<OwnerDashboardPage />);

    expect(await screen.findByText("Bugünkü Randevular")).toBeInTheDocument();
    expect(screen.getByText("Günlük Satış Özeti")).toBeInTheDocument();
    expect(screen.getByText("Net Nakit Tahsilat")).toBeInTheDocument();
  });
});

describe("OwnerAppointmentsPage", () => {
  it("boş listede EmptyState gösterir", async () => {
    routeMock((url) => (url.includes("/appointments") ? [] : BUSINESSES));

    renderPage(<OwnerAppointmentsPage />);

    expect(await screen.findByText("Randevu bulunamadı.")).toBeInTheDocument();
  });
});

describe("OwnerFinancePage", () => {
  it.each([true, false])("finans sekmelerini API yanıtlarıyla gösterir (kayıt var: %s)", async (hasRows) => {
    const date = "2026-12-08T12:00:00Z";
    routeMock((url) => {
      if (url.includes("/finance/sales")) return {
        items: hasRows ? [{ id: "s1", soldAt: date, grandTotal: 120, currency: "TRY", status: 1 }] : [],
        page: 1, pageSize: 50, totalCount: hasRows ? 63 : 0, totalGrandTotal: hasRows ? 7560 : 0,
      };
      if (url.includes("/finance/payments")) return hasRows
        ? [{ id: "p1", saleId: "s1", amount: 40, currency: "TRY", paidAt: date, paymentMethod: 0, isRefund: false }]
        : [];
      if (url.includes("/finance/cash-sessions")) return hasRows
        ? [{ id: "c1", openedAt: date, openingCash: 80, status: 0 }]
        : [];
      return BUSINESSES;
    });
    renderPage(<OwnerFinancePage />);
    expect(await screen.findByText(hasRows ? "120 TL" : "Bu filtrelerle satış kaydı bulunamadı.")).toBeInTheDocument();
    expect(screen.getByText(hasRows ? "1-50 / 63" : "0-0 / 0")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("tab", { name: "Tahsilatlar" }));
    expect(await screen.findByText(hasRows ? "40 TL" : "Bu filtrelerle tahsilat kaydı bulunamadı.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("tab", { name: "Kasa" }));
    expect(await screen.findByText(hasRows ? "80 TL" : "Bu filtrelerle kasa oturumu bulunamadı.")).toBeInTheDocument();
  });
});
