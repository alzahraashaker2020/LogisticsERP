using System.Reflection;
using LogisticsERP.Application.Finance;
using LogisticsERP.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace LogisticsERP.Tests;
public sealed class LayeringArchitectureTests {
 static string SourceFile([System.Runtime.CompilerServices.CallerFilePath]string path="")=>path;
 [Fact] public void Application_Does_Not_Reference_Api_Data_Or_Database_Drivers(){var names=typeof(FinanceService).Assembly.GetReferencedAssemblies().Select(a=>a.Name).ToArray();Assert.DoesNotContain("LogisticsERP.Api",names);Assert.DoesNotContain("LogisticsERP.Data",names);Assert.DoesNotContain("Microsoft.Data.SqlClient",names);Assert.DoesNotContain("Microsoft.EntityFrameworkCore",names);}
 [Fact] public void Ef_Model_Maps_Existing_Schemas_And_Concurrency(){using var db=LogisticsErpDbContext.Create("Server=localhost;Database=ModelOnly;Integrated Security=true;TrustServerCertificate=true");Assert.Equal(101,db.Model.GetEntityTypes().Count());var credential=db.Model.FindEntityType(typeof(LogisticsERP.Data.Entities.SecAuthCredential))!;Assert.Equal("sec",credential.GetSchema());Assert.True(credential.FindProperty("RowVersion")!.IsConcurrencyToken);Assert.False(db.Database.GetDbConnection().State==System.Data.ConnectionState.Open);}
 [Fact] public void Financial_Business_Rules_Reject_Invalid_Requests_Without_A_Database(){Assert.NotNull(FinanceRules.ValidateSettlement(new(1,new(2026,2,1),new(2026,1,1),Guid.NewGuid())));Assert.NotNull(FinanceRules.ValidateSettlement(new(1,new(2026,1,1),new(2026,2,1),Guid.NewGuid()){ShipmentIds=[2,2]}));Assert.NotNull(FinanceRules.ValidatePayment(new(1,100,"CASH","Receipt",Guid.NewGuid(),[new(2,50)])));}
 [Fact] public void Api_Source_Contains_No_Database_Commands_Or_Repository_Injection(){
  var directory=new DirectoryInfo(Path.GetDirectoryName(SourceFile())!).Parent!.Parent!;Assert.True(Directory.Exists(Path.Combine(directory.FullName,"src","LogisticsERP.Api")));
  foreach(var file in Directory.GetFiles(Path.Combine(directory!.FullName,"src","LogisticsERP.Api"),"*.cs",SearchOption.AllDirectories).Where(f=>!f.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar))){var text=File.ReadAllText(file);Assert.DoesNotContain("new SqlConnection",text);Assert.DoesNotContain("new SqlCommand",text);Assert.DoesNotContain("ExecuteSqlRaw",text);Assert.DoesNotContain("ExecuteReaderAsync",text);Assert.DoesNotMatch(@"\bI\w+Repository\s+\w+",text);}
 }}




