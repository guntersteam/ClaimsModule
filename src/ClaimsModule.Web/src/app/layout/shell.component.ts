import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatToolbarModule } from '@angular/material/toolbar';
import { NavigationCancel, NavigationEnd, NavigationError, NavigationStart, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { catchError, filter, map, of } from 'rxjs';
import { AuthApi } from '../core/api/auth-api.service';
import { MockUser } from '../core/api/api.models';
import { SessionStore } from '../core/auth/session.store';
import { UserDirectory } from '../core/auth/user-directory.service';
import { NotificationService } from '../core/http/notification.service';
import { HumanizePipe } from '../shared/pipes';

/** Authenticated layout ([S] §11.4): top app bar with navigation, signed-in user and role, and the role switcher. */
@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatDividerModule,
    MatProgressBarModule,
    HumanizePipe,
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
})
export class ShellComponent {
  protected readonly session = inject(SessionStore);
  private readonly router = inject(Router);
  private readonly notifications = inject(NotificationService);
  private readonly directory = inject(UserDirectory);

  protected readonly switching = signal(false);
  protected readonly mockUsers = toSignal(inject(AuthApi).mockUsers().pipe(catchError(() => of([] as MockUser[]))), {
    initialValue: [] as MockUser[],
  });
  protected readonly navigating = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationStart || e instanceof NavigationEnd || e instanceof NavigationCancel || e instanceof NavigationError),
      map((e) => e instanceof NavigationStart),
      takeUntilDestroyed(),
    ),
    { initialValue: false },
  );

  constructor() {
    // Names for user ids (G-1); reloaded whenever the signed-in user changes.
    effect(() => {
      if (this.session.user()) {
        this.directory.load();
      } else {
        this.directory.reset();
      }
    });
  }

  /** Role switcher for testing ([S] §11.4): signs in as another seeded user and stays on the current page. */
  protected switchTo(user: MockUser): void {
    this.switching.set(true);
    this.session.login(user.username).subscribe({
      next: () => {
        this.switching.set(false);
        this.notifications.info(`Signed in as ${user.displayName} (${user.role}).`);
        void this.router.navigateByUrl(this.router.url, { onSameUrlNavigation: 'reload' });
      },
      error: () => this.switching.set(false),
    });
  }

  protected signOut(): void {
    this.session.logout('signed-out');
  }
}
