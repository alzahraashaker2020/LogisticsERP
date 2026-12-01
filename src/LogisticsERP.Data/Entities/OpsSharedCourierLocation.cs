using Microsoft.EntityFrameworkCore;
namespace LogisticsERP.Data.Entities;
[Keyless] public sealed class OpsSharedCourierLocation{public long UserID{get;set;}public long CompanyID{get;set;}public long CourierID{get;set;}public long BranchID{get;set;}public string CourierName{get;set;}="";public double Latitude{get;set;}public double Longitude{get;set;}public double Accuracy{get;set;}public DateTime CapturedAt{get;set;}public bool IsSharing{get;set;}}
