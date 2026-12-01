import {execFileSync} from 'node:child_process';
import {resolve} from 'node:path';
import {test,expect,openNavigationSections} from './api-test';
test.skip(process.env['ERP_OPERATIONS_TESTMODE']!=='YES','Isolated shipping Excel harness only');
test('Excel creation, receiving, sorting and assignment with partial errors, filtered templates, correction and lost-response replay',async({page,request},info)=>{
 const companyId=Number(process.env['ERP_OP_COMPANY']);const auth=await request.post('/api/v1/auth/login',{data:{companyId,username:process.env['ERP_OP_USERNAME'],password:process.env['ERP_OP_PASSWORD']}});expect(auth.status()).toBe(200);const tokens=await auth.json(),headers={Authorization:'Bearer '+tokens.accessToken};
 try {
  expect((await(await request.get('/api/v1/system/database-readiness',{headers})).json()).database).toBe('LogisticsERP_UpgradeValidation');
  const branch=await request.post('/api/v1/core/branches',{headers,data:{branchCode:'EX-B',name:'فرع Excel'}});expect(branch.status()).toBe(201);const branchId=(await branch.json()).branchId;
  const wh=await request.post('/api/v1/core/branches/'+branchId+'/warehouses',{headers,data:{warehouseCode:'EX-W',name:'مخزن Excel',isDefault:true}});expect(wh.status()).toBe(201);
  const owners:Record<string,number>={};for(const[kind,code]of [['merchants','EX-M'],['couriers','EX-C'],['agents','EX-A']]){const r=await request.post('/api/v1/parties/'+kind,{headers,data:{code,name:'طرف Excel '+kind,...(kind==='couriers'?{branchId}:{})}});expect(r.status()).toBe(201);owners[kind]=(await r.json()).id;}
  for(const kind of ['merchants','agents']){const links=await request.get('/api/v1/parties/'+kind+'/'+owners[kind]+'/branches',{headers});expect((await request.put('/api/v1/parties/'+kind+'/'+owners[kind]+'/branches',{headers:{...headers,'If-Match':links.headers()['etag']},data:{items:[{branchId,isActive:true,...(kind==='merchants'?{isDefault:true}:{})}]}})).status()).toBe(200);}
  const governorateId=Number(process.env['ERP_OP_GOV']),areaId=Number(process.env['ERP_OP_AREA']);for(const kind of ['couriers','agents']){const coverage=await request.get('/api/v1/parties/'+kind+'/'+owners[kind]+'/coverage',{headers});expect((await request.put('/api/v1/parties/'+kind+'/'+owners[kind]+'/coverage',{headers:{...headers,'If-Match':coverage.headers()['etag']},data:{items:[{governorateId,areaId,isActive:true}]}})).status()).toBe(200);}
  for(const[kind,fee]of [['merchants',35],['couriers',7],['agents',12]] as const){expect((await request.post('/api/v1/pricing/'+kind+(kind==='couriers'?'':'/'+owners[kind]),{headers,data:{governorateId,areaId,fee,effectiveFrom:new Date(Date.now()-86400000).toISOString()}})).status()).toBe(201);}
  await page.goto('/login');await page.getByLabel('رقم الشركة',{exact:true}).fill(String(companyId));await page.getByLabel('اسم المستخدم',{exact:true}).fill(process.env['ERP_OP_USERNAME']!);await page.getByLabel('كلمة المرور',{exact:true}).fill(process.env['ERP_OP_PASSWORD']!);await page.getByRole('button',{name:'تسجيل الدخول',exact:true}).click();await openNavigationSections(page);
  const panel=page.locator('app-shipment-excel');const download=async(name:string,target:string)=>{const event=page.waitForEvent('download');await panel.getByRole('button',{name,exact:true}).click();await(await event).saveAs(target);};
  const edit=(source:string,target:string,mode:string)=>execFileSync(process.env['ERP_TEST_PYTHON']!,[resolve('e2e/shipment-workbook-fixture.py'),source,target,mode,process.env['ERP_OP_GOV_CODE']!]);
  const verify=async(file:string)=>{await panel.getByLabel('ملف عمليات الشحن',{exact:true}).setInputFiles(file);await panel.getByRole('button',{name:'التحقق من ملف الشحنات',exact:true}).click();await expect(panel.getByRole('button',{name:'تنفيذ الصفوف السليمة',exact:true})).toBeEnabled();};
  await page.locator('aside').getByRole('link',{name:'إنشاء شحنة',exact:true}).click();const creationTemplate=info.outputPath('creation-template.xlsx'),creationInput=info.outputPath('creation-input.xlsx');await download('تنزيل قالب إنشاء الشحنات',creationTemplate);edit(creationTemplate,creationInput,'creation');await verify(creationInput);await expect(panel.getByRole('status')).toContainText('جاهز 1، مطابق 0، مرفوض 1');await panel.getByRole('button',{name:'تنفيذ الصفوف السليمة',exact:true}).click();await expect(panel.getByText('نتيجة التنفيذ:',{exact:false})).toContainText('نُفذ 1');
  const errors=info.outputPath('creation-errors.xlsx'),corrected=info.outputPath('creation-corrected.xlsx');await download('تنزيل الصفوف غير المنفذة',errors);edit(errors,corrected,'correct');await verify(corrected);await panel.getByRole('button',{name:'تنفيذ الصفوف السليمة',exact:true}).click();await expect(panel.getByText('نتيجة التنفيذ:',{exact:false})).toContainText('نُفذ 1');await verify(corrected);await expect(panel.getByRole('status')).toContainText('جاهز 0، مطابق 1، مرفوض 0');
  for(const[kind,label]of [['receiving','استلام الشحنات'],['sorting','فرز الشحنات'],['assignment','إسناد الشحنات']]){
   await page.locator('aside').getByRole('link',{name:label,exact:true}).click();await panel.getByLabel('فرع قالب Excel',{exact:true}).selectOption({label:'فرع Excel'});await panel.getByLabel('تاجر قالب Excel',{exact:true}).selectOption({label:'EX-M — طرف Excel merchants'});
   const template=info.outputPath(kind+'-template.xlsx'),input=info.outputPath(kind+'-input.xlsx');await download('تنزيل قالب الشحنات الجاهزة',template);edit(template,input,kind);await verify(input);await expect(panel.getByRole('status')).toContainText('جاهز 2، مطابق 0، مرفوض 0');
   if(kind==='assignment'){let dropped=false;await page.route('**/api/v1/shipment-excel/assignment/import',async route=>{if(!dropped){const r=await route.fetch();expect(r.status()).toBe(200);dropped=true;await route.fulfill({status:503,contentType:'application/problem+json',body:'{"title":"Injected lost response"}'});}else await route.continue();});await panel.getByRole('button',{name:'تنفيذ الصفوف السليمة',exact:true}).click();await expect(panel.getByRole('button',{name:'إعادة تأكيد نفس الطلب',exact:true})).toBeEnabled();await panel.getByRole('button',{name:'إعادة تأكيد نفس الطلب',exact:true}).click();await expect(panel.getByText('نتيجة التنفيذ:',{exact:false})).toContainText('مطابق 2');await page.unroute('**/api/v1/shipment-excel/assignment/import');}
   else{await panel.getByRole('button',{name:'تنفيذ الصفوف السليمة',exact:true}).click();await expect(panel.getByText('نتيجة التنفيذ:',{exact:false})).toContainText('نُفذ 2');}
   await verify(input);await expect(panel.getByRole('status')).toContainText('جاهز 0، مطابق 2، مرفوض 0');
  }
  const ships=(await(await request.get('/api/v1/shipments',{headers})).json()).items;expect(ships).toHaveLength(2);for(const ship of ships){const assignments=(await(await request.get('/api/v1/shipments/'+ship.id+'/assignments',{headers})).json());expect(assignments).toHaveLength(1);expect(assignments[0].capturedFee).toBe(assignments[0].assigneeType==='COURIER'?7:12);}
  const first=ships.find((s:any)=>s.status==='ASSIGNED_TO_COURIER')!;
  const actionPanel=page.locator('app-action-excel');
  const run=async(path:string,code:string,values:Record<string,string>,lost=false)=>{
   await openNavigationSections(page);await page.locator('aside a[href="/'+path+'"]').click();await actionPanel.getByLabel('إجراء ملف Excel',{exact:true}).selectOption(code);
   const template=info.outputPath(code+'-template.xlsx'),input=info.outputPath(code+'-input.xlsx');
   const download=page.waitForEvent('download');await actionPanel.getByRole('button',{name:'تنزيل قالب إجراء فارغ',exact:true}).click();await(await download).saveAs(template);
   execFileSync(process.env['ERP_TEST_PYTHON']!,[resolve('e2e/action-workbook-fixture.py'),template,input,JSON.stringify(values)]);
   const verifyAction=async()=>{await actionPanel.getByLabel('ملف إجراء Excel',{exact:true}).setInputFiles(input);await actionPanel.getByRole('button',{name:'التحقق من ملف الإجراء',exact:true}).click();};
   await verifyAction();await expect(actionPanel.getByText('نتيجة التحقق:',{exact:false}),code+' '+await actionPanel.locator('table').innerText()).toContainText('جاهز 1، مطابق 0، مرفوض 0');
   if(lost){let dropped=false;await page.route('**/workbook-actions/'+code+'/import',async route=>{if(!dropped){const r=await route.fetch();expect(r.status()).toBe(200);dropped=true;await route.fulfill({status:503,contentType:'application/problem+json',body:'{"title":"Injected lost response"}'});}else await route.continue();});}
   await actionPanel.getByRole('button',{name:'تنفيذ الصفوف السليمة من الإجراء',exact:true}).click();
   if(lost){await actionPanel.getByRole('button',{name:'إعادة تأكيد نفس الإجراء',exact:true}).click();await expect(actionPanel.getByText('نتيجة التنفيذ:',{exact:false})).toContainText('مطابق 1');await page.unroute('**/workbook-actions/'+code+'/import');}
   else await expect(actionPanel.getByText('نتيجة التنفيذ:',{exact:false})).toContainText('نُفذ 1، مطابق 0، لم يُنفذ 0، غير مؤكد 0');
   await verifyAction();await expect(actionPanel.getByText('نتيجة التحقق:',{exact:false})).toContainText('جاهز 0، مطابق 1، مرفوض 0');
  };
  const assignments=await(await request.get('/api/v1/shipments/'+first.id+'/assignments',{headers})).json();
  await run('delivery','delivery-confirm',{'رقم الشحنة':first.trackingNo,'معرف سجل الإجراء':String(assignments[0].id)});
  await run('delivery','delivery-dispatch',{'رقم الشحنة':first.trackingNo});
  await run('delivery','delivery-attempt',{'رقم الشحنة':first.trackingNo,'نتيجة التوصيل':'DELIVERED','اسم المستلم':'عميل اختبار'});
  const attempts=await(await request.get('/api/v1/shipments/'+first.id+'/delivery-attempts',{headers})).json();
  await run('collections','collections-goods',{'رقم الشحنة':first.trackingNo,'معرف محاولة التسليم':String(attempts[0].id),'المبلغ':'100'});
  await run('collections','collections-shipping',{'رقم الشحنة':first.trackingNo,'المبلغ':'35'});
  const goods=await(await request.get('/api/v1/shipments/'+first.id+'/collections',{headers})).json(),fee=await(await request.get('/api/v1/shipments/'+first.id+'/shipping-fees',{headers})).json();
  await run('cash-handovers','handovers-create',{'الفرع':'EX-B','المندوب / الوكيل':'C:EX-C','بنود التحصيل (G أو F)':`G:${goods.collections[0].id}=50.00;F:${fee.collections[0].id}`});
  const handovers=(await(await request.get('/api/v1/cash-handovers',{headers})).json()).items;expect(handovers[0].expectedAmount).toBe(85);
  await run('cash-handovers','handovers-submit',{'معرف سجل الإجراء':String(handovers[0].id)});
  await run('cash-handovers','handovers-confirm',{'معرف سجل الإجراء':String(handovers[0].id),'المبلغ':'85'});
  const accounts=(await(await request.get('/api/v1/finance/accounts',{headers})).json()).items;const account=accounts.find((a:any)=>a.partyType==='MERCHANT');
  await run('settlements','settlements-create',{'الحساب المالي':String(account.id),'من تاريخ YYYY-MM-DD':new Date(Date.now()-86400000).toISOString().slice(0,10),'إلى تاريخ YYYY-MM-DD':new Date(Date.now()+86400000).toISOString().slice(0,10),'أرقام الشحنات مفصولة بـ ;':first.trackingNo});
  const settlement=(await(await request.get('/api/v1/finance/settlements',{headers})).json()).items[0];
  await run('settlements','settlements-approve',{'معرف سجل الإجراء':String(settlement.id),'سبب / إثبات الإجراء':'اعتماد اختبار'});
  await run('payments','payments-create',{'معرف التسوية':String(settlement.id),'المبلغ':'50','طريقة الدفع':'CASH','مرجع العملية':'BROWSER-PAY'},true);
  const payments=(await(await request.get('/api/v1/finance/payments',{headers})).json()).items;expect(payments).toHaveLength(1);
  await run('payments','payments-confirm',{'معرف سجل الإجراء':String(payments[0].id),'سبب / إثبات الإجراء':'تأكيد اختبار'});
  await run('returns','post-request',{'رقم الشحنة':first.trackingNo,'سبب المرتجع':'CUSTOMER_REQUEST','تفاصيل الإجراء':'طلب العميل'});
  await page.evaluate(()=>{if(document.activeElement instanceof HTMLElement)document.activeElement.blur();window.scrollTo(0,0);});await page.screenshot({path:'screenshots/action-excel-desktop.png',fullPage:true,animations:'disabled'});await page.setViewportSize({width:390,height:844});await page.evaluate(()=>window.scrollTo(0,0));await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);await page.screenshot({path:'screenshots/action-excel-mobile.png',fullPage:true,animations:'disabled'});
 }finally{await request.post('/api/v1/auth/logout',{headers,data:{refreshToken:tokens.refreshToken},timeout:5000}).catch(()=>{});}
});





