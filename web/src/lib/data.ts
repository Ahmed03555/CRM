import "server-only";
import { cache } from "react";
import { apiGet } from "@/lib/api/server";
import { toQuery } from "@/lib/api/shared";
import type { Activity, Attachment, CompanyRow, ContactDetails, ContactRow, CursorPage, Dashboard, DealBoard, LeadRow, Paged, TicketRow } from "@/lib/types";

/**
 * Data-access layer for Server Components. Every page goes through these functions,
 * so URLs/params are defined once (no duplicated API code) and cache() de-duplicates
 * identical calls made by different components during the same request.
 */
type ListParams = { page?: string; search?: string; pageSize?: number } & Record<string, string | number | undefined>;

export const getDashboard = cache(() => apiGet<Dashboard>("/dashboard"));

export const getContacts = cache((p: ListParams) => apiGet<Paged<ContactRow>>(`/contacts${toQuery({ pageSize: 20, ...p })}`));
export const getContact = cache((id: string) => apiGet<ContactDetails>(`/contacts/${id}`));

export const getCompanies = cache((p: ListParams) => apiGet<Paged<CompanyRow>>(`/companies${toQuery({ pageSize: 20, ...p })}`));
export const getLeads = cache((p: ListParams) => apiGet<Paged<LeadRow>>(`/leads${toQuery({ pageSize: 20, ...p })}`));
export const getTickets = cache((p: ListParams) => apiGet<Paged<TicketRow>>(`/tickets${toQuery({ pageSize: 20, ...p })}`));

export const getDealBoard = cache(() => apiGet<DealBoard>("/deals/board"));

export const getActivities = cache((filter: string) => apiGet<CursorPage<Activity>>(`/activities?${filter}&pageSize=10`));
export const getAttachments = cache((entityType: string, entityId: string) =>
  apiGet<Attachment[]>(`/attachments${toQuery({ entityType, entityId })}`),
);
