import { test as base, expect, APIRequestContext, APIResponse } from '@playwright/test';
function wrappedResponse(response: APIResponse): APIResponse {
  return new Proxy(response, {
    get(target, key) {
      if (key === 'json')
        return async () => {
          const value = await target.json();
          if (target.url().includes('/api/v1/') && value && 'viewModel' in value) {
            expect(value.statusCode).toBe(target.status());
            expect(typeof value.statusMessage).toBe('string');
            return value.viewModel;
          }
          return value;
        };
      const member = Reflect.get(target, key);
      return typeof member === 'function' ? member.bind(target) : member;
    },
  });
}
function wrappedRequest(request: APIRequestContext): APIRequestContext {
  return new Proxy(request, {
    get(target, key) {
      const member = Reflect.get(target, key);
      if (['get', 'post', 'patch', 'put', 'delete', 'head', 'fetch'].includes(String(key)))
        return async (...args: unknown[]) => wrappedResponse(await member.apply(target, args));
      return typeof member === 'function' ? member.bind(target) : member;
    },
  });
}
export const test = base.extend({
  request: async ({ request }, use) => {
    await use(wrappedRequest(request));
  },
});
export { expect };
export type { Page } from '@playwright/test';
// Workflow tests explicitly open the navigation sections before selecting their screens.
export async function openNavigationSections(page:import('@playwright/test').Page){
  const sidebar=page.locator('aside');await sidebar.waitFor({state:'visible'});
  for(const button of await sidebar.locator('.section-toggle').all())if(await button.getAttribute('aria-expanded')!=='true')await button.click();
}
