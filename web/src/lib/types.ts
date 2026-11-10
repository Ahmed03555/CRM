/** DTOs returned by the .NET API (camelCase JSON, enums as strings). */

export type Paged<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
};

export type CursorPage<T> = { items: T[]; nextCursor?: string; hasMore: boolean };

export type CurrentUser = {
  id: string;
  email: string;
  fullName: string;
  role: "Admin" | "Manager" | "SalesRep" | "Support";
  teamName?: string;
};

export type ContactRow = {
  id: string;
  firstName: string;
  lastName: string;
  email?: string;
  phone?: string;
  jobTitle?: string;
  companyId?: string;
  companyName?: string;
  ownerName?: string;
  avatarUrl?: string;
  tags: string[];
  createdAtUtc: string;
};

export type ContactDetails = ContactRow & {
  source: string;
  openDealCount: number;
  openTicketCount: number;
  pendingActivityCount: number;
};

export type CompanyRow = {
  id: string;
  name: string;
  domain?: string;
  industry?: string;
  employeeCount?: number;
  ownerName?: string;
  contactCount: number;
  logoUrl?: string;
  tags: string[];
};

export type LeadRow = {
  id: string;
  firstName: string;
  lastName: string;
  email?: string;
  companyName?: string;
  source: string;
  status: string;
  score: number;
  ownerName?: string;
  createdAtUtc: string;
};

export type TicketRow = {
  id: string;
  number: string;
  subject: string;
  status: string;
  priority: "Low" | "Medium" | "High" | "Urgent";
  assigneeName?: string;
  contactName?: string;
  slaDueAtUtc: string;
  isSlaBreached: boolean;
};

export type DealCard = {
  id: string;
  title: string;
  amount: number;
  currency: string;
  companyName?: string;
  expectedCloseDate?: string;
};

export type DealBoard = {
  pipelineId: string;
  pipelineName: string;
  columns: {
    stageId: string;
    stageName: string;
    probability: number;
    dealCount: number;
    totalAmount: number;
    weightedAmount: number;
    deals: DealCard[];
  }[];
};

export type Activity = {
  id: string;
  type: string;
  subject: string;
  dueAtUtc?: string;
  completedAtUtc?: string;
  isOverdue: boolean;
  assignedToName?: string;
};

export type Attachment = {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  url?: string;
  webpUrl?: string;
  avifUrl?: string;
  thumbnailUrl?: string;
  status: "Processing" | "Ready" | "Failed";
};

export type Dashboard = {
  kpis: {
    openDeals: number;
    openPipelineAmount: number;
    weightedPipelineAmount: number;
    wonThisMonth: number;
    wonDealsThisMonth: number;
    winRatePercent: number;
    newLeadsThisMonth: number;
    openTickets: number;
    breachedTickets: number;
    overdueActivities: number;
  };
  pipeline: { stage: string; order: number; count: number; amount: number }[];
  revenue: { year: number; month: number; won: number }[];
  leadSources: { source: string; count: number }[];
};

export type SearchHit = { id: string; type: string; title: string; subtitle?: string; url: string };

export type NotificationItem = {
  id: string;
  title: string;
  message: string;
  link?: string;
  isRead: boolean;
  createdAtUtc: string;
};

export type ProblemDetails = { title?: string; detail?: string; status?: number; errors?: Record<string, string[]> };
