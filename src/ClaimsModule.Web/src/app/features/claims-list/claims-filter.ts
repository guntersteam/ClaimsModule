import { ParamMap, Params } from '@angular/router';
import { CLAIM_STATUSES, ClaimListQuery, ClaimStatus } from '../../core/api/api.models';

export const PAGE_SIZE_OPTIONS = [10, 20, 50, 100] as const;
export const DEFAULT_PAGE_SIZE = 20;

/** Claims list filter as kept in the URL query string ([S] §11.1 filter bar, P3-7 handler filter). */
export interface ClaimsFilter {
  statuses: ClaimStatus[];
  dateFrom: string | null; // yyyy-MM-dd (loss date, inclusive)
  dateTo: string | null; // yyyy-MM-dd (loss date, inclusive)
  handlerId: string | null;
  assignedToMe: boolean;
  causeOfLossCode: string | null;
  search: string;
  page: number; // 1-based
  pageSize: number;
}

export const EMPTY_FILTER: ClaimsFilter = {
  statuses: [],
  dateFrom: null,
  dateTo: null,
  handlerId: null,
  assignedToMe: false,
  causeOfLossCode: null,
  search: '',
  page: 1,
  pageSize: DEFAULT_PAGE_SIZE,
};

const DATE = /^\d{4}-\d{2}-\d{2}$/;

export function parseFilter(params: ParamMap): ClaimsFilter {
  const statuses = params.getAll('status').filter((s): s is ClaimStatus => (CLAIM_STATUSES as readonly string[]).includes(s));
  const page = Number(params.get('page'));
  const size = Number(params.get('pageSize'));
  const date = (key: string) => {
    const value = params.get(key);
    return value && DATE.test(value) ? value : null;
  };
  return {
    statuses,
    dateFrom: date('dateFrom'),
    dateTo: date('dateTo'),
    handlerId: params.get('handler'),
    assignedToMe: params.get('mine') === 'true',
    causeOfLossCode: params.get('cause'),
    search: params.get('search') ?? '',
    page: Number.isInteger(page) && page > 0 ? page : 1,
    pageSize: (PAGE_SIZE_OPTIONS as readonly number[]).includes(size) ? size : DEFAULT_PAGE_SIZE,
  };
}

/** Query params for the router; defaults are omitted so URLs stay short. */
export function toQueryParams(filter: ClaimsFilter): Params {
  return {
    status: filter.statuses.length ? filter.statuses : null,
    dateFrom: filter.dateFrom,
    dateTo: filter.dateTo,
    handler: filter.assignedToMe ? null : filter.handlerId,
    mine: filter.assignedToMe ? 'true' : null,
    cause: filter.causeOfLossCode,
    search: filter.search.trim() || null,
    page: filter.page > 1 ? filter.page : null,
    pageSize: filter.pageSize !== DEFAULT_PAGE_SIZE ? filter.pageSize : null,
  };
}

/** API query. Loss-date bounds are whole local days: from 00:00 to 23:59:59.999. */
export function toApiQuery(filter: ClaimsFilter, currentUserId: string | null): ClaimListQuery {
  return {
    status: filter.statuses,
    dateFrom: filter.dateFrom ? localDayBoundary(filter.dateFrom, false) : undefined,
    dateTo: filter.dateTo ? localDayBoundary(filter.dateTo, true) : undefined,
    assignedHandlerId: (filter.assignedToMe ? currentUserId : filter.handlerId) ?? undefined,
    causeOfLossCode: filter.causeOfLossCode ?? undefined,
    search: filter.search.trim() || undefined,
    page: filter.page,
    pageSize: filter.pageSize,
  };
}

export function isFiltered(filter: ClaimsFilter): boolean {
  return (
    filter.statuses.length > 0 ||
    !!filter.dateFrom ||
    !!filter.dateTo ||
    !!filter.handlerId ||
    filter.assignedToMe ||
    !!filter.causeOfLossCode ||
    filter.search.trim().length > 0
  );
}

function localDayBoundary(day: string, endOfDay: boolean): string {
  const [year, month, date] = day.split('-').map(Number);
  const value = endOfDay ? new Date(year, month - 1, date, 23, 59, 59, 999) : new Date(year, month - 1, date, 0, 0, 0, 0);
  return value.toISOString();
}
