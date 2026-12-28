import { BreakpointObserver, BreakpointState } from '@angular/cdk/layout';
import { TestBed } from '@angular/core/testing';
import { BehaviorSubject } from 'rxjs';
import { Theme } from './theme';

describe('Theme', () => {
  const KEY = 'candidate-portal.theme';
  const root = document.documentElement;
  let device: BehaviorSubject<BreakpointState>;

  beforeEach(() => {
    device = new BehaviorSubject<BreakpointState>({ matches: false, breakpoints: {} });
    TestBed.configureTestingModule({
      providers: [{ provide: BreakpointObserver, useValue: { observe: () => device } }],
    });
  });

  afterEach(() => {
    localStorage.clear();
    delete root.dataset['theme'];
  });

  it('follows the device until the user chooses', () => {
    const theme = TestBed.inject(Theme);
    expect(theme.isDark()).toBe(false);

    device.next({ matches: true, breakpoints: {} });
    expect(theme.isDark()).toBe(true);
  });

  it('remembers a choice that differs from the device, and forgets it when switched back', () => {
    const theme = TestBed.inject(Theme);

    theme.toggle();
    expect(theme.isDark()).toBe(true);
    expect(root.dataset['theme']).toBe('dark');
    expect(localStorage.getItem(KEY)).toBe('dark');

    theme.toggle();
    expect(theme.isDark()).toBe(false);
    expect(root.dataset['theme']).toBeUndefined();
    expect(localStorage.getItem(KEY)).toBeNull();
  });

  it('uses the saved choice, and ignores anything else', () => {
    localStorage.setItem(KEY, 'dark');
    expect(TestBed.inject(Theme).isDark()).toBe(true);

    TestBed.resetTestingModule();
    localStorage.setItem(KEY, 'purple');
    expect(TestBed.inject(Theme).isDark()).toBe(false);
  });

  it('still switches when storage is blocked', () => {
    const blocked = () => {
      throw new Error('Blocked');
    };
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(blocked);
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(blocked);

    const theme = TestBed.inject(Theme);
    theme.toggle();

    expect(theme.isDark()).toBe(true);
    vi.restoreAllMocks();
  });
});
