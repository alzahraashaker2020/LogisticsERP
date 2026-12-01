using LogisticsERP.Application.Database;
using LogisticsERP.Domain;
using Xunit;
namespace LogisticsERP.Tests;
public class RequiredDatabaseObjectsTests
{
    [Fact] public void Catalog_Has_No_Duplicate_Objects()
    {
        var names = RequiredDatabaseObjects.All.Select(x => x.QualifiedName).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
    [Fact] public void Catalog_Includes_Phase4_And_Audit()
    {
        Assert.Contains(RequiredDatabaseObjects.All, x => x.QualifiedName == "fin.usp_Phase4_ConfirmPayment");
        Assert.Contains(RequiredDatabaseObjects.All, x => x.QualifiedName == "audit.FinancialChangeLog");
    }
    [Fact] public void QualifiedName_Combines_Schema_And_Name()
        => Assert.Equal("ops.Shipment", new DatabaseObject("ops", "Shipment", "U").QualifiedName);
}
