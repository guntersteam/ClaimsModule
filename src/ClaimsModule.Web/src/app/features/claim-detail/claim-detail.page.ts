import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTabsModule } from '@angular/material/tabs';
import { Router, RouterLink } from '@angular/router';
import { StatePanelComponent } from '../../shared/components/state-panel.component';
import { ClaimDetailStore } from './claim-detail.store';
import { ClaimHeaderComponent } from './claim-header.component';
import { AuditTabComponent, DetailTab } from './tabs/audit-tab.component';
import { DocumentsTabComponent } from './tabs/documents-tab.component';
import { OverviewTabComponent } from './tabs/overview-tab.component';
import { PartiesTabComponent } from './tabs/parties-tab.component';
import { ReservesTabComponent } from './tabs/reserves-tab.component';
import { ValidationIssuesPanelComponent } from './validation-issues-panel.component';

const TABS: readonly DetailTab[] = ['overview', 'parties', 'reserves', 'documents', 'audit'];

/** [S] §11.3 Claim Detail: always-visible header plus five tabs. The selected tab is kept in the URL (?tab=). */
@Component({
  selector: 'app-claim-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ClaimDetailStore],
  imports: [
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatTabsModule,
    StatePanelComponent,
    ClaimHeaderComponent,
    ValidationIssuesPanelComponent,
    OverviewTabComponent,
    PartiesTabComponent,
    ReservesTabComponent,
    DocumentsTabComponent,
    AuditTabComponent,
  ],
  template: `
    <section class="page">
      <a mat-button routerLink="/claims" class="back"><mat-icon>arrow_back</mat-icon>Claims</a>

      @switch (store.loadState()) {
        @case ('loading') {
          <app-state-panel state="loading" message="Loading claim…" />
        }
        @case ('not-found') {
          <div class="card">
            <app-state-panel state="empty" message="This claim doesn't exist, or it belongs to another organisation.">
              <a mat-stroked-button routerLink="/claims">Back to claims</a>
            </app-state-panel>
          </div>
        }
        @case ('error') {
          <div class="card">
            <app-state-panel state="error" message="The claim could not be loaded." (retry)="store.refresh()" />
          </div>
        }
        @default {
          <app-claim-header />
          <app-validation-issues-panel />
          <mat-tab-group
            class="tabs"
            [selectedIndex]="tabIndex()"
            (selectedIndexChange)="selectTab(tabs[$event])"
            mat-stretch-tabs="false"
            animationDuration="0ms"
          >
            <mat-tab label="Overview">
              <ng-template matTabContent><div class="tab-pane"><app-overview-tab /></div></ng-template>
            </mat-tab>
            <mat-tab label="Parties">
              <ng-template matTabContent><div class="tab-pane"><app-parties-tab [highlight]="highlightFor('parties')" /></div></ng-template>
            </mat-tab>
            <mat-tab label="Reserves">
              <ng-template matTabContent><div class="tab-pane"><app-reserves-tab [highlight]="highlightFor('reserves')" /></div></ng-template>
            </mat-tab>
            <mat-tab label="Documents">
              <ng-template matTabContent><div class="tab-pane"><app-documents-tab [highlight]="highlightFor('documents')" /></div></ng-template>
            </mat-tab>
            <mat-tab label="Audit log">
              <ng-template matTabContent><div class="tab-pane"><app-audit-tab (openRelated)="selectTab($event.tab, $event.id)" /></div></ng-template>
            </mat-tab>
          </mat-tab-group>
        }
      }
    </section>
  `,
  styles: `
    .page {
      display: grid;
      grid-template-columns: minmax(0, 1fr); /* wide tables scroll inside their card instead of widening the page */
      gap: 16px;
    }
    .back {
      justify-self: start;
    }
    .tabs {
      background: var(--mat-sys-surface);
      border-radius: 12px;
      border: 1px solid var(--mat-sys-outline-variant);
      padding: 0 8px 8px;
    }
    .tab-pane {
      padding: 16px 4px 4px;
    }
  `,
})
export class ClaimDetailPage {
  /** Route parameter and query parameters (withComponentInputBinding). */
  readonly claimId = input.required<string>();
  readonly tab = input<string | undefined>();
  readonly highlight = input<string | undefined>();

  protected readonly store = inject(ClaimDetailStore);
  private readonly router = inject(Router);
  protected readonly tabs = TABS;

  protected readonly currentTab = computed<DetailTab>(() => {
    const tab = this.tab() as DetailTab | undefined;
    return tab && TABS.includes(tab) ? tab : 'overview';
  });
  protected readonly tabIndex = computed(() => TABS.indexOf(this.currentTab()));

  constructor() {
    effect(() => this.store.load(this.claimId()));
  }

  protected highlightFor(tab: DetailTab): string | null {
    return this.currentTab() === tab ? (this.highlight() ?? null) : null;
  }

  protected selectTab(tab: DetailTab, highlight?: string): void {
    void this.router.navigate([], {
      queryParams: { tab: tab === 'overview' ? null : tab, highlight: highlight ?? null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }
}
