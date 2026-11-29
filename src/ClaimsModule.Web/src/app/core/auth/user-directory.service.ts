import { computed, inject, Injectable, signal } from '@angular/core';
import { DirectoryUser } from '../api/api.models';
import { ReferenceDataApi } from '../api/reference-data-api.service';

/**
 * Reserve, document and audit DTOs carry user ids only (gap G-1). GET /api/users/handlers returns every user of the
 * organisation, not just handlers.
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
