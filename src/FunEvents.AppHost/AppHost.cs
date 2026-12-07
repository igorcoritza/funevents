var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql");
var db = sql.AddDatabase("funevents");

builder.AddDotnetProject("api", "../FunEvents.Api/FunEvents.Api.csproj")
    .WithReference(db)
    .WaitFor(db);

builder.Build().Run();
