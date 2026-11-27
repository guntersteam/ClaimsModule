import { ChangeDetectionStrategy, Component, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { Router } from '@angular/router';
import { MockUser } from '../../core/api/api.models';
import { AuthApi } from '../../core/api/auth-api.service';
import { SessionStore } from '../../core/auth/session.store';
import { BadgeComponent } from '../../shared/components/badge.component';
import { StatePanelComponent } from '../../shared/components/state-panel.component';
import { HumanizePipe } from '../../shared/pipes';

/** Mock sign-in ([S] §11.4, [T] §3.7.4, Q-33): pick one of the seeded users; the API issues a real JWT. */
@Component({
  selector: 'app-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatCardModule, MatIconModule, BadgeComponent, StatePanelComponent, HumanizePipe],
  template: `
    <main class="login">
      <section class="card panel" aria-labelledby="login-title">
        <div class="brand">
          <mat-icon aria-hidden="true">shield</mat-icon>
          <h1 id="login-title">Claims Module</h1>
        </div>
        <p class="muted">Sign in as one of the test users. Each role sees the actions it is allowed to perform.</p>

        @if (reason() === 'expired') {
          <p class="notice" role="status">Your session has expired. Please sign in again.</p>
        }

        @if (state() === 'ready') {
          <ul class="users" aria-label="Test users">
            @for (user of users(); track user.username) {
              <li>
                <button
                  mat-stroked-button
                  type="button"
                  class="user"
                  [disabled]="busy() !== null"
                  (click)="signIn(user)"
                  [attr.data-testid]="'login-' + user.username"
                >
                  <mat-icon aria-hidden="true">account_circle</mat-icon>
                  <span class="name">{{ user.displayName }}</span>
                  <app-badge [tone]="user.role === 'Handler' ? 'neutral' : 'info'">{{ user.role | humanize }}</app-badge>
                  @if (busy() === user.username) {
                    <span class="muted">Signing in…</span>
                  }
                </button>
              </li>
            }
          </ul>
        } @else {
          <app-state-panel
            [state]="state() === 'loading' ? 'loading' : 'error'"
            message="Test users could not be loaded. The API may be unavailable or mock sign-in disabled (Auth:MockLoginEnabled)."
            (retry)="load()"
          />
        }
      </section>
    </main>
  `,
  styles: `
    .login {
      min-height: 100vh;
      display: grid;
      place-items: center;
      padding: 16px;
      box-sizing: border-box;
      background: linear-gradient(160deg, var(--mat-sys-primary) 0 35%, var(--mat-sys-surface-container-low) 35%);
    }
    .panel {
      width: min(460px, 100%);
      padding: 32px;
      box-sizing: border-box;
    }
    .brand {
      display: flex;
      align-items: center;
      gap: 8px;
      color: var(--mat-sys-primary);
      margin-bottom: 8px;
    }
    .notice {
      background: var(--tone-warning-bg);
      color: var(--tone-warning-fg);
      padding: 8px 12px;
      border-radius: 8px;
    }
    .users {
      list-style: none;
      padding: 0;
      margin: 16px 0 0;
      display: grid;
      gap: 8px;
    }
    .user {
      width: 100%;
      justify-content: flex-start;
      height: 52px;
    }
    .name {
      margin: 0 8px;
      flex: 1;
      text-align: left;
    }
  `,
})
export class LoginPage implements OnInit {
  /** Query parameters (bound through withComponentInputBinding). */
  readonly returnUrl = input<string | undefined>();
  readonly reason = input<string | undefined>();

  private readonly authApi = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly users = signal<MockUser[]>([]);
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly busy = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.authApi.mockUsers().subscribe({
      next: (users) => {
        this.users.set(users);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }

  protected signIn(user: MockUser): void {
    this.busy.set(user.username);
    this.session.login(user.username).subscribe({
      next: () => {
        this.busy.set(null);
        const target = this.returnUrl();
        void this.router.navigateByUrl(target && target.startsWith('/') && !target.startsWith('//') ? target : '/claims');
      },
      error: () => this.busy.set(null),
    });
  }
}
