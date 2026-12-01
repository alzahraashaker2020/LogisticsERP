import { test, expect, openNavigationSections } from './api-test';
test.skip(process.env['ERP_OPERATIONS_TESTMODE'] !== 'YES','Isolated harness only');
test('separate regional price screens, shared courier price, conflicts and coverage', async({page,request})=>{
 const response=await request.post('/api/v1/auth/login',{data:{companyId:Number(process.env['ERP_OP_COMPANY']),username:process.env['ERP_OP_USERNAME'],password:process.env['ERP_OP_PASSWORD']}});
 expect(response.status()).toBe(200);const tokens=await response.json(), headers={Authorization:'Bearer '+tokens.accessToken};
 try {
  const ready=await request.get('/api/v1/system/database-readiness',{headers});expect((await ready.json()).database).toBe('LogisticsERP_UpgradeValidation');
  const branch=await request.post('/api/v1/core/branches',{headers,data:{branchCode:'P-B',name:'Pricing branch'}});expect(branch.status()).toBe(201);const branchId=(await branch.json()).branchId;
  const owners:Record<string,number>={};
  for(const kind of ['merchants','agents','couriers']) {
   const owner=await request.post('/api/v1/parties/'+kind,{headers,data:{code:'P-'+kind,name:'Pricing '+kind,...(kind==='couriers'?{branchId}:{})}});expect(owner.status()).toBe(201);owners[kind]=(await owner.json()).id;
  }
  await page.goto('/login');await page.getByLabel('رقم الشركة',{exact:true}).fill(process.env['ERP_OP_COMPANY']!);await page.getByLabel('اسم المستخدم',{exact:true}).fill(process.env['ERP_OP_USERNAME']!);await page.getByLabel('كلمة المرور',{exact:true}).fill(process.env['ERP_OP_PASSWORD']!);await page.getByRole('button',{name:'تسجيل الدخول',exact:true}).click();await openNavigationSections(page);
  const from=new Date(Date.now()+3600000);const local=new Date(from.getTime()-from.getTimezoneOffset()*60000).toISOString().slice(0,16);
  for(const [kind,label,fee] of [['merchants','تسعير التاجر',50],['agents','تسعير الوكيل',30],['couriers','تسعير المندوب',20]] as const) {
   await page.locator('aside').getByRole('link',{name:label,exact:true}).click();await expect(page.getByRole('heading',{name:label,exact:true})).toBeVisible();
   if(kind!=='couriers') await page.getByLabel('الجهة',{exact:true}).selectOption({label:'P-'+kind+' — Pricing '+kind});
   await expect(page.getByRole('button',{name:'تحديث الأسعار',exact:true})).toBeEnabled();
   const picker=page.locator('app-master-multi-select').filter({hasText:'مناطق التسعير'});await picker.locator('summary').click();await picker.getByLabel(new RegExp(process.env['ERP_OP_GOV_CODE']!)).first().check();await picker.locator('summary').click();
   await page.getByLabel('الرسوم بالجنيه',{exact:true}).fill(String(fee));await page.getByLabel('بداية سريان السعر',{exact:true}).fill(local);await page.getByRole('button',{name:'حفظ أسعار المناطق المحددة',exact:true}).click();await expect(page.getByText('تم حفظ السعر، إصدار 1',{exact:false})).toBeVisible();await expect(page.locator('tbody')).toContainText(fee.toFixed(2));
   const url='/api/v1/pricing/'+kind+(kind==='couriers'?'':'/'+owners[kind]);
   const prices=await request.get(url,{headers});expect((await prices.json()).items[0].fee).toBe(fee);
   const conflict=await request.post(url,{headers,data:{governorateId:Number(process.env['ERP_OP_GOV']),areaId:Number(process.env['ERP_OP_AREA']),fee,effectiveFrom:from.toISOString()}});expect(conflict.status()).toBe(409);
   if(kind!=='merchants') {
    await page.getByLabel('صاحب التغطية',{exact:true}).selectOption({label:'P-'+kind+' — Pricing '+kind});const coverage=page.locator('app-master-multi-select').filter({hasText:'محافظات ومناطق التغطية'});await expect(coverage).toBeVisible();await coverage.locator('summary').click();await coverage.getByLabel(new RegExp(process.env['ERP_OP_GOV_CODE']!)).first().check();await coverage.locator('summary').click();await page.getByRole('button',{name:'حفظ التغطية المختارة كاملة',exact:true}).click();await expect(page.getByRole('button',{name:'حفظ التغطية المختارة كاملة',exact:true})).toBeEnabled();
    const actual=await request.get('/api/v1/parties/'+kind+'/'+owners[kind]+'/coverage',{headers});expect((await actual.json()).filter((x:any)=>x.isActive).length).toBe(1);
   }
  }
  await page.screenshot({path:'screenshots/pricing-desktop.png',fullPage:true,animations:'disabled'});await page.setViewportSize({width:390,height:844});await expect(page.locator('aside')).not.toBeInViewport();await page.screenshot({path:'screenshots/pricing-mobile.png',fullPage:true,animations:'disabled'});
 } finally {await request.post('/api/v1/auth/logout',{headers,data:{refreshToken:tokens.refreshToken}});}
});



