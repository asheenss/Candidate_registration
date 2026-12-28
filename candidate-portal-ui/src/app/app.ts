import { Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { Theme } from './core/theme';

@Component({
  selector: 'app-root',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(Theme);

  /** The public sees only registration. The route guards protect the other pages; this just hides the links. */
  protected readonly links = computed(() => [
    { path: '/register', label: 'Candidate Registration' },
    ...(this.auth.isSignedIn()
      ? [
          { path: '/candidates', label: 'Candidate Directory' },
          { path: '/dashboard', label: 'Dashboard' },
          { path: '/activity', label: 'Activity Log' },
        ]
      : []),
  ]);

  protected signOut(): void {
    this.auth.signOut();
    void this.router.navigateByUrl('/register');
  }
}
