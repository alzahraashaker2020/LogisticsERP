import { test, expect, openNavigationSections } from './api-test';
test.skip(process.env['ERP_OPERATIONS_TESTMODE']!=='YES','Isolated report harness only');
test('all sixteen reports load and export, with shipment pagination and applied geographic filters',async({page,request})=>{
 const login=await request.post('/api/v1/auth/login',{data:{companyId:Number(process.env['ERP_OP_COMPANY']),username:process.env['ERP_OP_USERNAME'],password:process.env['ERP_OP_PASSWORD']}});expect(login.status()).toBe(200);const tokens=await login.json(),headers={Authorization:'Bearer '+tokens.accessToken};
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
 try{
  const ready=await request.get('/api/v1/system/database-readiness',{headers});expect((await ready.json()).database).toBe('LogisticsERP_UpgradeValidation');
  const branches=await request.post('/api/v1/core/branches',{headers,data:{branchCode:'R-B',name:'Reports branch'}});expect(branches.status()).toBe(201);const branch=(await branches.json()).branchId;
  const merchants=await request.get('/api/v1/parties/merchants',{headers});const merchant=(await merchants.json()).items.find((x:any)=>x.code==='REPORT').id;
  const links=await request.get('/api/v1/parties/merchants/'+merchant+'/branches',{headers});expect((await request.put('/api/v1/parties/merchants/'+merchant+'/branches',{headers:{...headers,'If-Match':links.headers()['etag']},data:{items:[{branchId:branch,isDefault:true,isActive:true}]}})).status()).toBe(200);
  expect((await request.post('/api/v1/pricing/merchants/'+merchant,{headers,data:{governorateId:Number(process.env['ERP_OP_GOV']),areaId:Number(process.env['ERP_OP_AREA']),fee:35,effectiveFrom:new Date(Date.now()-86400000).toISOString()}})).status()).toBe(201);
  for(let n=0;n<31;n++){const r=await request.post('/api/v1/shipments',{headers,data:{merchantId:merchant,branchId:branch,governorateId:Number(process.env['ERP_OP_GOV']),areaId:Number(process.env['ERP_OP_AREA']),customerName:'Report customer '+n,customerMobile:'01000000123',customerAddress:'Report address',orderAmount:200,itemCount:1}});expect(r.status()).toBe(201);}
  const accounts=await request.get('/api/v1/finance/accounts',{headers});const account=(await accounts.json()).items.find((x:any)=>x.merchantId===merchant).id;
  await page.goto('/login');await page.getByLabel('رقم الشركة',{exact:true}).fill(process.env['ERP_OP_COMPANY']!);await page.getByLabel('اسم المستخدم',{exact:true}).fill(process.env['ERP_OP_USERNAME']!);await page.getByLabel('كلمة المرور',{exact:true}).fill(process.env['ERP_OP_PASSWORD']!);await page.getByRole('button',{name:'تسجيل الدخول',exact:true}).click();await openNavigationSections(page);
  await page.locator('aside').getByRole('link',{name:'مركز التقارير',exact:true}).click();await expect(page.getByRole('heading',{name:'مركز التقارير',exact:true})).toBeVisible();
  const reports=['ملخص التشغيل','تقرير الشحنات','عهدة الشحنات الحالية','محاولات التوصيل','تقرير المرتجعات','الانتظار والتأخير','تحصيل قيمة البضاعة','تحصيل رسوم الشحن','توزيع رسوم الشحن','العهد النقدية','تقرير التسويات','تقرير المدفوعات','رد مبالغ العملاء','ملخص النقدية','كشف حساب التاجر والمندوب والوكيل','المطابقة المالية'];
  for(const label of reports){
   await page.locator('main').getByRole('link',{name:label,exact:true}).click();await expect(page.getByRole('heading',{name:label,exact:true})).toBeVisible();
   if(label==='كشف حساب التاجر والمندوب والوكيل'){await page.getByLabel('الحساب المالي',{exact:true}).selectOption(String(account));await page.getByRole('button',{name:'عرض التقرير',exact:true}).click();}
   await expect(page.getByRole('button',{name:'تصدير Excel — كل النتائج',exact:true})).toBeEnabled();await expect(page.getByRole('alert')).toHaveCount(0);
   if(label==='تقرير الشحنات'){
    await expect(page.getByText(/عدد النتائج: 31/)).toBeVisible();await expect(page.locator('tbody tr')).toHaveCount(25);await page.getByRole('button',{name:'التالي',exact:true}).click();await expect(page.locator('tbody tr')).toHaveCount(6);
    await page.getByLabel('المحافظة',{exact:true}).selectOption(process.env['ERP_OP_GOV']!);await page.getByRole('button',{name:'عرض التقرير',exact:true}).click();await expect(page.getByRole('button',{name:'عرض التقرير',exact:true})).toBeEnabled();
    await page.getByLabel('المحافظة',{exact:true}).selectOption('');const requested=page.waitForRequest(r=>r.url().includes('/shipments/export'));const download=page.waitForEvent('download');await page.getByRole('button',{name:'تصدير Excel — كل النتائج',exact:true}).click();expect((await requested).url()).toContain('governorateId='+process.env['ERP_OP_GOV']);const file=await download;expect(await file.failure()).toBeNull();await file.saveAs('screenshots/reports-all-shipments.xlsx');
    await page.evaluate(()=>{if(document.activeElement instanceof HTMLElement)document.activeElement.blur();});await page.screenshot({path:'screenshots/reports-desktop.png',fullPage:true,animations:'disabled'});
    await page.setViewportSize({width:390,height:844});await expect(page.locator('aside')).not.toBeInViewport();await page.screenshot({path:'screenshots/reports-mobile.png',fullPage:true,animations:'disabled'});await page.setViewportSize({width:1440,height:1000});
   }else{const download=page.waitForEvent('download');await page.getByRole('button',{name:'تصدير Excel — كل النتائج',exact:true}).click();const file=await download;expect(file.suggestedFilename()).toMatch(/\.xlsx$/);expect(await file.failure()).toBeNull();}
   await page.getByRole('link',{name:'كل التقارير',exact:true}).click();await expect(page.getByRole('heading',{name:'مركز التقارير',exact:true})).toBeVisible();
  }
  expect(errors).toEqual([]);
 }finally{await request.post('/api/v1/auth/logout',{headers,data:{refreshToken:tokens.refreshToken}});}
});

