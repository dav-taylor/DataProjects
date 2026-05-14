// See LICENSE.txt for MIT.
global using DataCoreLib;
using Microsoft.AspNet.OData.Extensions;
using DataAPI;

// Create builder and add services
var builder = WebApplication.CreateBuilder(args);

// Access configuration system
var config = builder.Configuration;

// Add services to the container.
var services = builder.Services;
services.AddOData();
services.AddBlobService(config["blob:container"]!, config["blob:connectionString"]!);
services.AddActiveEntityService();

// Configure the HTTP request pipeline.
var app = builder.Build();
if (app.Environment.IsDevelopment()) 
    app.UseDeveloperExceptionPage();
else 
    app.UseHsts();

// Show recovery message the first time data.zip is downloaded in the background
if (!File.Exists("data.zip"))
{
    app.MapFallback(() => "Application in recovery mode. Downloading database from storage backend");
    app.Run();
    // Return (exit application) as nothing else should run when recovering first database.
    return;
}

// Ensure databases immediately load into memory on startup
_ = Task.Run(() => (Database.ABR, Database.Company, Database.BusinessName, Database.ACNC, Database.TM));

// GET /
app.MapGet("/", () => "The site is live");

// GET /api/search/78006570878
app.MapGet("/api/search/{id}", (string id) => Database.LookupById(id).ToResponse());

// GET /api/search/findbyname/?search=abc%20learning
app.MapGet("/api/search/findbyname/", (string search) => Database.LookupByName(search).ToResponse());

// GET /api/search/bulk-search?ids=080859721&ids=079009340
app.MapGet("/api/search/bulk-search/", (string[] ids, ActiveEntityService service) => service.BulkSearch(ids));

// Used to proactively check for a new database (or you can wait for the 10 minute checks)
app.MapGet("/refresh-data", (BlobDownloadTriggerService service) => service.StartDownloadIfNewFileIsAvailable());

// GET /odata/businessregister/
app.MapODataBusinessRegister();

app.Run();