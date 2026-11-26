using ClaimsModule.API.Hosting;
using ClaimsModule.Application;
using ClaimsModule.Infrastructure;
using ClaimsModule.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddClaimsApi(builder.Configuration);

var app = builder.Build();

app.UseClaimsApi();

app.Run();

public partial class Program;
