// See LICENSE.txt for MIT.
global using System;
global using System.Linq;
global using System.Text;
using Microsoft.Extensions.Configuration;
using DataCoreLib;
using System.Globalization;
using System.IO;
using System.Net.Http;

SetCulture("en-au");

// Create configuration 
ConfigurationBuilder builder = new();
builder.AddUserSecrets<Program>();
builder.AddEnvironmentVariables();
if (File.Exists("appsettings.json")) builder.AddJsonFile("appsettings.json");
var config = builder.Build();

if (args.Length is 0 || args.Any(x => x.Contains("help") || x.Contains('?')))
{
    Console.WriteLine($"""
    DataParser.exe (dotnet DataParser.dll) is a utility to download data.gov ABR, Company, BusinessName and ACNC data.

    To download data files (stored in temp directory) use: "DataParser download"
    To parse downloaded files (in the temp directory) use: "DataParser process"
    Note: Parsed output files are stored in the {FileUtility.DataSubDir} directory.
    To compress data files to a zip deployment file use: "DataParser zip"
    To deploy zip file use: "DataParser deploy" (if deployment has been configured in code)
    To perform everything (download->parse[process]->zip) use: "DataParser run"
    """);
}

// Capture parsers warning to assist with debugging bad data
var parserWarnings = new StringBuilder();
Console.SetError(new StringWriter(parserWarnings));

if (args.ContainsAny("run", "download"))
{
    // Download files from data.gov.au to the temp directory
    Console.WriteLine("Download started");
    await Download.DownloadAsync<DomainName>();
    await Download.DownloadAsync<ACNC>();
    await Download.DownloadAsync<BusinessName>();
    await Download.DownloadAsync<Company>();
    await Download.DownloadAsync<TM>();
    await Download.DownloadAsync<ABR>();
    Console.WriteLine("Download completed\n");
}

if (args.ContainsAny("run", "process"))
{
    // Parse downloaded files (in temp directory), writing final output to the data directory
    // Key parameters:
    // *dateFields*  defines which columns should be parsed as dates (we normalize the various formats). 
    // *fieldLimits* is a dictionary defining maximum length of column text (after this values are truncated).
    // *skipFields*  defines which columns should be skipped (not included in the output data file). 
    // Warning: Entire record must be less that 256 characters (so truncate appropriately if needed)
    Console.WriteLine("Parsing started");
    await Parse.ParseAsync<DomainName>(fieldLimits: new() { [0] = 100 }, linePreprocessor: line => line + new string('\t',10)); // Add tabs for 11 field format
    await Parse.ParseAsync<TM>(fieldLimits: new() { [2] = 90, [3] = 70 }, dateFields: [5, 6, 7]);
    await Parse.ParseAsync<ACNC>(fieldLimits: new() { [1] = 90, [2] = 60, [5] = 60 }, dateFields: [6]);
    await Parse.ParseAsync<BusinessName>(fieldLimits: new() { [1] = 170 }, dateFields: [3, 4], skipFields: [0]);
    await Parse.ParseAsync<Company>(fieldLimits: new() { [13] = 80 }, dateFields: [6, 14], fieldPreprocessor: fields => { if (fields[12] == "0") fields[12] = ""; });
    await Parse.ParseAsync<ABR>(fieldLimits: new() { [11] = 180 }, dateFields: [2], skipFields: [10]);
    Console.WriteLine("Parsing completed\n");
}

if (args.ContainsAny("run", "zip"))
{
    // Compress data directory into data.zip (using LZ4 compression)
    Console.WriteLine("Zip file generation started");
    await FileUtility.CreateZipArchiveAsync(includedSubDirs: [
        ABR.SubDir,
        Company.SubDir,
        BusinessName.SubDir,
        ACNC.SubDir,
        TM.SubDir,
        DomainName.SubDir
    ]);

    // Validate general size of each database and ensure common names and ids exist
    {
        Console.WriteLine("Running database validation checks");
        // Required to reload from the zipfile
        Database.Reload();

        // We perform sanity checks on the generated zip database (actualSize values were last checked Jan 2026)
        // We check for "WORLD VISION" and their ABN "28004778081" because it is in every database.
        // We use a OpenIntel for .au domains (not official) so the actualSize is much higher.
        // We set minSize to 1 as if there are issues downloading the source domains always generates a single entry.
        ValidateData<DomainName>( minSize: 1, actualSize: 2642153, name: "AUDA.ORG.AU", id: "AUDA.ORG.AU");
        ValidateData<TM>(minSize: 2200000, actualSize: 2259822, name: "WORLD VISION", id: "430327");                // Use ApplicationNumber here
        ValidateData<ACNC>(minSize: 60000, actualSize: 64757, name: "WORLD VISION", id: "28004778081");             // Use ABN here
        ValidateData<Company>(minSize: 4000000, actualSize: 4271169, name: "WORLD VISION", id: "004778081");        // Use ACN here
        ValidateData<BusinessName>(minSize: 3000000, actualSize: 3253707, name: "WORLD VISION", id: "28004778081"); // Use ABN here
        ValidateData<ABR>(minSize: 18000000, actualSize: 19846472, name: "WORLD VISION", id: "28004778081");        // Use ABN here
        Console.WriteLine("Success validating zip database");
    }
    Console.WriteLine("Zip file generation completed\n");
}

// Zip database can be uploaded to blob storage if we make it to this line
if (args.ContainsAny("run", "deploy"))
{
    var (container, connectionString) = (config["blob:container"], config["blob:connectionString"]);
    if (string.IsNullOrWhiteSpace(container) || string.IsNullOrWhiteSpace(connectionString))
    {
        Console.WriteLine("Skipping data.zip blob upload because configuration does not include blob:container and blob:connectionString");
        return;
    }

    Console.WriteLine("Uploading data.zip to blob storage");
    var blobStorage = new BlobStorage(container, connectionString);
    await blobStorage.UploadAsync();

    // Send optional proactive ping to endpoint to notify availability of newly uploaded data.zip
    var notifyUrl = config["blob:notifyUrl"];
    if (!string.IsNullOrWhiteSpace(notifyUrl))
    {
        Console.WriteLine("Sending HTTP GET (refresh notification): " + notifyUrl);
        _ = await new HttpClient().GetStringAsync(notifyUrl);
    }
}

return;

// This validation function allows each database to be verified as containing at least minSize 
// records, and checks that the supplied name and number appears at least once in the actual data.
void ValidateData<T>(int minSize, int actualSize, string name = null, string id = null) where T : IEntity
{
    var database = Database.Get<T>();
    var count = database.Count;
    Console.WriteLine($"{typeof(T).Name} database contains {count:N0} records");

    if (database.Count < minSize) throw new Exception($"""
        Validation of {typeof(T).Name} data in zip database failed because there were only {count:N0} records.
        This is less than the validation minimum of {minSize:N0} records (Note: last time we manually checked there were {actualSize:N0}) records.
        """);

    if (name != null && database.Search(name, maxResults: 1).Count() is 0) throw new Exception($"""
        Validation of {typeof(T).Name} data in zip database failed because we could not find '{name}' in the database.
        """);

    if (id != null && database.SearchById(id, maxResults: 1).Count() is 0) throw new Exception($"""
        Validation of {typeof(T).Name} data in zip database failed because we could not find number '{id}' in the database.
        """);
}

// Set culture for AU date formatting
void SetCulture(string culture)
{
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); // Required for ACNC XLSX parsing
    var ci = CultureInfo.GetCultureInfo(culture);
    System.Threading.Thread.CurrentThread.CurrentCulture = ci;
    System.Threading.Thread.CurrentThread.CurrentUICulture = ci;
    CultureInfo.DefaultThreadCurrentCulture = ci;
    CultureInfo.DefaultThreadCurrentUICulture = ci;   
}