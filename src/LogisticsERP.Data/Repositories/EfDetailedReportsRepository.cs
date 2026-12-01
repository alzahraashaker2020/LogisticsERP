using System.Data;
using Microsoft.EntityFrameworkCore;
using LogisticsERP.Application.Reporting;
using LogisticsERP.Application.BranchAccess;
namespace LogisticsERP.Data.Repositories;

public sealed class EfDetailedReportsRepository(IDbContextFactory<LogisticsErpDbContext> factory,BranchAccessContext scope):IDetailedReportsRepository {
 public async Task<DetailedReportResult> GetDetailedReportAsync(long company,string report,DetailedReportQuery q,CancellationToken ct,bool export=false) {
  await using var db=await factory.CreateDbContextAsync(ct);
  await Database.BranchSqlContext.Open((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),ct,scope);
  if(report is "settlements" or "payments" or "refunds" && scope.Scope?.AllBranches!=true) return new(403,Error:"All-branches supervision required");
  if(q.BranchId is not null && !await db.Branches.AnyAsync(x=>x.CompanyID==company&&x.BranchID==q.BranchId,ct) ||
     q.MerchantId is not null && !await db.PartyMerchants.AnyAsync(x=>x.CompanyID==company&&x.MerchantID==q.MerchantId,ct) ||
     q.AccountId is not null && !await db.FinFinancialAccounts.AnyAsync(x=>x.CompanyID==company&&x.FinancialAccountID==q.AccountId,ct))
     return new(404,Error:"Report scope not found");
  // One serializable read snapshot keeps count, monetary totals and page/export rows consistent.
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var shipments=db.OpsShipments.AsNoTracking().Where(s=>s.CompanyID==company && (scope.BranchId==null||s.BranchID==scope.BranchId));
  var accounts=db.FinFinancialAccounts.AsNoTracking().Where(a=>a.CompanyID==company);
  IQueryable<DetailedReportRow> rows=report switch {
   "collections" => from c in db.OpsCollectionTransactions.AsNoTracking() join s in shipments on c.ShipmentID equals s.ShipmentID
     let handed=(from l in db.OpsCashHandoverLines join h in db.OpsCashHandovers on l.CashHandoverID equals h.CashHandoverID where l.CollectionID==c.CollectionID && h.CompanyID==company && h.StatusCode=="CONFIRMED" select (decimal?)l.AllocatedAmount).Sum()??0
     select new DetailedReportRow {Id=c.CollectionID,Reference=c.ReferenceNo,AtUtc=c.CollectionAt,ShipmentId=s.ShipmentID,TrackingNo=s.TrackingNo,BranchId=s.BranchID,MerchantId=s.MerchantID,GovernorateId=s.GovernorateID,AreaId=s.AreaID,HolderType=c.CollectedByType,HolderId=c.CourierID??c.AgentID,Status=c.StatusCode,Method=c.PaymentMethodCode,Amount=c.Amount,SecondAmount=handed,ThirdAmount=c.StatusCode=="CONFIRMED" && c.ReversalOfCollectionID==null?c.Amount-handed:0},
   "shipping-fees" => from c in db.OpsShippingFeeCollections.AsNoTracking() join s in shipments on c.ShipmentID equals s.ShipmentID where c.CompanyID==company
     let handed=(from l in db.OpsCashHandoverShippingFeeLines join h in db.OpsCashHandovers on l.CashHandoverID equals h.CashHandoverID where l.ShippingFeeCollectionID==c.ShippingFeeCollectionID && h.CompanyID==company && h.StatusCode=="CONFIRMED" select (decimal?)l.AllocatedAmount).Sum()??0
     select new DetailedReportRow {Id=c.ShippingFeeCollectionID,Reference=c.ReferenceNo,AtUtc=c.CollectionAt,ShipmentId=s.ShipmentID,TrackingNo=s.TrackingNo,BranchId=s.BranchID,MerchantId=s.MerchantID,GovernorateId=s.GovernorateID,AreaId=s.AreaID,HolderType=c.HolderType,HolderId=c.CourierID??c.AgentID,Status="COLLECTED",Amount=c.Amount,SecondAmount=handed,ThirdAmount=c.Amount-handed},
   "cash-handovers" => from h in db.OpsCashHandovers.AsNoTracking() where h.CompanyID==company && (scope.BranchId==null||h.BranchID==scope.BranchId)
     select new DetailedReportRow {Id=h.CashHandoverID,Reference=h.HandoverNo,AtUtc=h.CreatedAt,BranchId=h.BranchID,HolderType=h.HolderType,HolderId=h.CourierID??h.AgentID,Status=h.StatusCode,Amount=h.ExpectedAmount,SecondAmount=h.ConfirmedAmount??0,ThirdAmount=h.SubmittedAmount??0},
   "settlements" => from s in db.FinSettlements.AsNoTracking() join a in accounts on s.FinancialAccountID equals a.FinancialAccountID
     select new DetailedReportRow {Id=s.SettlementID,Reference=s.SettlementNo,AtUtc=s.CreatedAt,AccountId=a.FinancialAccountID,MerchantId=a.MerchantID,HolderType=a.PartyType,HolderId=a.MerchantID??a.CourierID??a.AgentID,Status=s.StatusCode,Amount=s.GrossAmount,SecondAmount=s.AdjustmentAmount,ThirdAmount=s.NetAmount},
   "payments" => from p in db.FinPayments.AsNoTracking() join a in accounts on p.FinancialAccountID equals a.FinancialAccountID
     select new DetailedReportRow {Id=p.PaymentID,Reference=p.PaymentNo,AtUtc=p.PaidAt,AccountId=a.FinancialAccountID,MerchantId=a.MerchantID,HolderType=a.PartyType,HolderId=a.MerchantID??a.CourierID??a.AgentID,Status=p.StatusCode,Method=p.PaymentMethodCode,Amount=p.Amount,SecondAmount=0,ThirdAmount=0},
   "refunds" => from r in db.OpsCustomerRefunds.AsNoTracking() join s in shipments on r.ShipmentID equals s.ShipmentID where r.CompanyID==company
     select new DetailedReportRow {Id=r.CustomerRefundID,Reference=r.Reference,AtUtc=r.RefundedAt,ShipmentId=s.ShipmentID,TrackingNo=s.TrackingNo,BranchId=s.BranchID,MerchantId=s.MerchantID,GovernorateId=s.GovernorateID,AreaId=s.AreaID,AccountId=r.FinancialAccountID,HolderType="MERCHANT",HolderId=s.MerchantID,Status="REFUNDED",Method=r.Method,Amount=r.Amount,SecondAmount=0,ThirdAmount=0},
   "shipping-charges" => from c in db.FinApiShippingCharges.AsNoTracking() join s in shipments on c.ShipmentID equals s.ShipmentID where c.CompanyID==company && c.FinalizedAt!=null
     select new DetailedReportRow {Id=s.ShipmentID,AtUtc=c.FinalizedAt,ShipmentId=s.ShipmentID,TrackingNo=s.TrackingNo,BranchId=s.BranchID,MerchantId=s.MerchantID,GovernorateId=s.GovernorateID,AreaId=s.AreaID,HolderType=c.HolderType,HolderId=c.CourierID??c.AgentID,Status=s.CurrentStatusCode,Amount=c.FeeDue,SecondAmount=c.HolderShare,ThirdAmount=c.CompanyShare??0},
   _=>throw new ArgumentException("Unknown report")
  };
  var start=q.From!.Value.ToDateTime(TimeOnly.MinValue);var end=q.To!.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
  rows=rows.Where(r=>r.AtUtc>=start&&r.AtUtc<end&&(q.BranchId==null||r.BranchId==q.BranchId)&&(q.MerchantId==null||r.MerchantId==q.MerchantId)&&
   (q.GovernorateId==null||r.GovernorateId==q.GovernorateId)&&(q.AreaId==null||r.AreaId==q.AreaId)&&(q.AccountId==null||r.AccountId==q.AccountId)&&
   (q.HolderType==null||r.HolderType==q.HolderType)&&(q.HolderId==null||r.HolderId==q.HolderId)&&(q.Status==null||r.Status==q.Status));
  var count=await rows.LongCountAsync(ct);if(export&&count>10000)return new(413,Error:"Narrow filters to at most 10000 rows");
  var totals=await rows.GroupBy(_=>1).Select(g=>new {Amount=g.Sum(x=>x.Amount),Second=g.Sum(x=>x.SecondAmount),Third=g.Sum(x=>x.ThirdAmount)}).SingleOrDefaultAsync(ct);
  var ordered=rows.OrderByDescending(r=>r.AtUtc).ThenByDescending(r=>r.Id);
  var items=await (export?ordered.Take(10000):ordered.Skip((q.Page-1)*q.PageSize).Take(q.PageSize)).ToListAsync(ct);
  await tx.CommitAsync(ct);
  return new(200,new(items,count,export?1:q.Page,export?items.Count:q.PageSize,totals?.Amount??0,totals?.Second??0,totals?.Third??0,DateTime.UtcNow));
 }
}


