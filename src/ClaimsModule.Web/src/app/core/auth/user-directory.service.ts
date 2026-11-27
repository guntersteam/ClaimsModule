import { computed, inject, Injectable, signal } from '@angular/core';
import { DirectoryUser } from '../api/api.models';
import { ReferenceDataApi } from '../api/reference-data-api.service';

/**
 * Resolves user ids to display names (gap G-1: reserve, document and audit DTOs carry ids only). Backed by
 * GET /api/users/handlers, which returns every user of the organisation.
 */
@Injectable({ providedIn: 'root' })
export class UserDirectory {
  private readonly referenceData = inject(ReferenceDataApi);
  private readonly users = signal<DirectoryUser[]>([]);
  private readonly byId = computed(() => new Map(this.users().map((u) => [u.userId, u])));

  readonly all = this.users.asReadonly();

  load(): void {
    this.referenceData.users().subscribe({
      next: (users) => this.users.set(users),
      error: () => this.users.set([]),
    });
  }

  reset(): void {
    this.users.set([]);
  }

  nameOf(userId: string | null | undefined): string {
    if (!userId) {
      return 'System';
    }
    return this.byId().get(userId)?.displayName ?? 'Unknown user';
  }
}
