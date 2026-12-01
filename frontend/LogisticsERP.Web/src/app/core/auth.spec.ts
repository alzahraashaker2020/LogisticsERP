import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors, HttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { Auth, authInterceptor, permissionGuard, signedInGuard } from './auth';
import { apiResponseInterceptor } from './api-response';
import { User } from './models';
const user: User = {
  userId: 2,
  companyId: 1,
  username: 'operator',
  permissions: ['OPS_SHIPMENTS_READ'],
  branchAccess: {
    branchId: 1,
    assigned: true,
    isActive: true,
    branchActive: true,
    allBranches: false,
  },
};
describe('Authenticated API and route access', () => {
  let auth: Auth, http: HttpClient, backend: HttpTestingController, router: Router;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiResponseInterceptor, authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    auth = TestBed.inject(Auth);
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);
  });
  afterEach(() => backend.verify());
  function session() {
    auth.tokens.set({ accessToken: 'old', refreshToken: 'refresh-old', expiresInSeconds: 900 });
    auth.user.set(user);
  }
  it('reads wrapped login and refresh tokens even on the raw authentication client', () => {
    auth.login(1, 'operator', 'test-password').subscribe();
    backend
      .expectOne('/api/v1/auth/login')
      .flush({
        viewModel: { accessToken: 'access', refreshToken: 'refresh', expiresInSeconds: 900 },
        statusCode: 200,
        statusMessage: 'OK',
      });
    const profile = backend.expectOne('/api/v1/auth/me');
    expect(profile.request.headers.get('Authorization')).toBe('Bearer access');
    profile.flush({ viewModel: user, statusCode: 200, statusMessage: 'OK' });
    auth.refresh().subscribe();
    backend
      .expectOne('/api/v1/auth/refresh')
      .flush({
        viewModel: {
          accessToken: 'next-access',
          refreshToken: 'next-refresh',
          expiresInSeconds: 900,
        },
        statusCode: 200,
        statusMessage: 'OK',
      });
    expect(auth.tokens()?.accessToken).toBe('next-access');
    expect(auth.tokens()?.refreshToken).toBe('next-refresh');
    expect(auth.signedIn()).toBe(true);
  });
  it('reads server permissions after login and authenticates the profile request', () => {
    auth.login(1, 'operator', 'not-a-real-password').subscribe();
    const login = backend.expectOne('/api/v1/auth/login');
    expect(login.request.headers.has('Authorization')).toBe(false);
    login.flush({ accessToken: 'access', refreshToken: 'refresh', expiresInSeconds: 900 });
    const profile = backend.expectOne('/api/v1/auth/me');
    expect(profile.request.headers.get('Authorization')).toBe('Bearer access');
    profile.flush(user);
    expect(auth.has('OPS_SHIPMENTS_READ')).toBe(true);
    expect(auth.has('FIN_PAYMENTS_MANAGE')).toBe(false);
    expect(auth.signedIn()).toBe(true);
  });
  it('shares one refresh across concurrent unauthorized requests and retries both once', () => {
    session();
    http.get('/api/v1/shipments').subscribe();
    http.get('/api/v1/core/branches').subscribe();
    const a = backend.expectOne('/api/v1/shipments'),
      b = backend.expectOne('/api/v1/core/branches');
    a.flush(null, { status: 401, statusText: 'Unauthorized' });
    b.flush(null, { status: 401, statusText: 'Unauthorized' });
    const refresh = backend.expectOne('/api/v1/auth/refresh');
    expect(refresh.request.body.refreshToken).toBe('refresh-old');
    refresh.flush({ accessToken: 'new', refreshToken: 'refresh-new', expiresInSeconds: 900 });
    for (const path of ['/api/v1/shipments', '/api/v1/core/branches']) {
      const retry = backend.expectOne(path);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
      retry.flush({});
    }
    expect(auth.tokens()?.refreshToken).toBe('refresh-new');
  });
  it('clears the session when refresh is rejected and does not loop', () => {
    session();
    http.get('/api/v1/shipments').subscribe({ error: () => {} });
    backend.expectOne('/api/v1/shipments').flush(null, { status: 401, statusText: 'Unauthorized' });
    backend
      .expectOne('/api/v1/auth/refresh')
      .flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(auth.signedIn()).toBe(false);
    expect(router.navigate).toHaveBeenCalledWith(['/login'], {
      queryParams: { sessionExpired: 1 },
    });
  });
  it('does not refresh a forbidden request or discard a valid session', () => {
    session();
    http.get('/api/v1/finance/cash-summary').subscribe({ error: () => {} });
    backend
      .expectOne('/api/v1/finance/cash-summary')
      .flush(null, { status: 403, statusText: 'Forbidden' });
    backend.expectNone('/api/v1/auth/refresh');
    expect(auth.signedIn()).toBe(true);
  });
  it('does not leak bearer credentials to external URLs', () => {
    session();
    http.get('https://example.test/resource').subscribe();
    const r = backend.expectOne('https://example.test/resource');
    expect(r.request.headers.has('Authorization')).toBe(false);
    r.flush({});
  });
  it('invalidates local state only after successful server logout', () => {
    session();
    auth.logout().subscribe();
    const r = backend.expectOne('/api/v1/auth/logout');
    expect(r.request.body.refreshToken).toBe('refresh-old');
    expect(auth.signedIn()).toBe(true);
    r.flush(null, { status: 204, statusText: 'No Content' });
    expect(auth.tokens()).toBeNull();
    expect(auth.user()).toBeNull();
  });
  it('does not claim server logout succeeded after a connection failure', () => {
    session();
    auth.logout().subscribe({ error: () => {} });
    backend.expectOne('/api/v1/auth/logout').error(new ProgressEvent('network'));
    expect(auth.signedIn()).toBe(true);
  });
  it('redirects anonymous deep links to login', () => {
    const result = TestBed.runInInjectionContext(() =>
      signedInGuard({} as ActivatedRouteSnapshot, { url: '/shipments/1' } as RouterStateSnapshot),
    );
    expect(result instanceof UrlTree).toBe(true);
    expect(router.serializeUrl(result as UrlTree)).toContain('/login?returnUrl=');
  });
  it('blocks a direct URL without its resource permission', () => {
    session();
    const result = TestBed.runInInjectionContext(() =>
      permissionGuard(
        { data: { permission: 'FIN_REPORTS_READ' } } as unknown as ActivatedRouteSnapshot,
        {} as RouterStateSnapshot,
      ),
    );
    expect(router.serializeUrl(result as UrlTree)).toBe('/access-denied');
  });
  it('ignores a late refresh response after local logout', () => {
    session();
    auth.refresh().subscribe({ error: () => {} });
    const r = backend.expectOne('/api/v1/auth/refresh');
    auth.clear();
    r.flush({ accessToken: 'late', refreshToken: 'late-refresh', expiresInSeconds: 900 });
    expect(auth.signedIn()).toBe(false);
    expect(auth.tokens()).toBeNull();
  });
});
