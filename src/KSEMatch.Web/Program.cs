using KSEMatch.Infrastructure;
using KSEMatch.Infrastructure.Analytics;
using KSEMatch.Web.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.AddProductAnalytics();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddWebPresentation();
builder.ConfigureHosting();

var app = builder.Build();
app.UseWebPipeline();
app.Run();

public partial class Program { }
