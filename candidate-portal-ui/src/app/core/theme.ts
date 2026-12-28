import { BreakpointObserver } from '@angular/cdk/layout';
import { DOCUMENT, Injectable, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';

type Mode = 'light' | 'dark';

/** index.html reads this too, to show the right colors before the app has started. */
const STORAGE_KEY = 'candidate-portal.theme';

/** Light or dark mode. Follows the device until the user chooses the other one. */
@Injectable({ providedIn: 'root' })
export class Theme {
  private readonly root = inject(DOCUMENT).documentElement;

  private readonly device = toSignal(
    inject(BreakpointObserver).observe('(prefers-color-scheme: dark)'),
    { requireSync: true },
  );
  private readonly choice = signal<Mode | null>(readChoice());

  readonly isDark = computed(() =>
    this.choice() ? this.choice() === 'dark' : this.device().matches,
  );

  toggle(): void {
    const dark = !this.isDark();
    // Choosing what the device already uses means following the device again.
    const choice = dark === this.device().matches ? null : dark ? 'dark' : 'light';
    this.choice.set(choice);
    if (choice) {
      this.root.dataset['theme'] = choice;
    } else {
      delete this.root.dataset['theme'];
    }
    saveChoice(choice);
  }
}

function readChoice(): Mode | null {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    return saved === 'light' || saved === 'dark' ? saved : null;
  } catch {
    return null; // Storage is blocked.
  }
}

function saveChoice(choice: Mode | null): void {
  try {
    if (choice) {
      localStorage.setItem(STORAGE_KEY, choice);
    } else {
      localStorage.removeItem(STORAGE_KEY);
    }
  } catch {
    // Storage is blocked, so the choice lasts until the page is reloaded.
  }
}
