// See LICENSE.txt for MIT.
using Microsoft.AspNet.OData;
using Microsoft.AspNet.OData.Builder;
using Microsoft.AspNet.OData.Extensions;
using Microsoft.AspNet.OData.Query;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OData.Edm;
using Microsoft.OData.UriParser;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
namespace DataAPI;

// Example OData Queries:
// https://localhost:5001/odata/businessregister/?$top=5&$skip=0&$filter=SearchString eq 'BHP BI'
// https://localhost:5001/odata/businessregister/?$top=5&$skip=0&$filter=Id eq '26008672179'
// https://localhost:5001/odata/businessregister/?$top=5&$skip=0&$filter=Name eq 'BUNNINGS GROUP LIMITED'
// https://localhost:5001/odata/businessregister/?$top=5&$skip=0&$filter=contains(Name,'AUDA FOUNDATION')
// https://localhost:5001/odata/businessregister/?$top=5&$skip=0&$filter=startswith(Name,'THE TRUSTEE FOR')
 
/// <summary>
/// OData controller useful for integration with 3rd party systems like Salesforce and Sharepoint
/// </summary>
public class BusinessRegisterController : ControllerBase
{
    const int MaxResults = 1000;

    readonly record struct ParsedFilter(string Operator, string PropertyName, string Value);

    [EnableQuery] // Keep OData for $skip / $top / etc.
    public IEnumerable<BusinessRegister> Get(ODataQueryOptions<BusinessRegister> options)
    {
        if (!TryParseFilter(options.Filter, out var filter))
        {
            return Database.ABR
                .Take(MaxResults)
                .Select(i => new BusinessRegister(i));
        }

        var value = filter.Value.ToUpper();

        return filter switch
        {
            { PropertyName: "id", Operator: "eq"} =>
                Database.ABR
                    .SearchById(value, maxResults: MaxResults)
                    .Select(i => new BusinessRegister(i) { SearchString = value } ),

            { PropertyName: "name", Operator: "eq" or "contains" or "startswith" } =>
                Database.ABR
                    .Search(value, maxResults: MaxResults)
                    .Select(i => new BusinessRegister(i) { SearchString = value } ),

            { PropertyName: "searchstring", Operator: var op and ("eq" or "contains" or "startswith") } =>
                Database.ABR
                    .FullTextSearch(op switch {
                        "startswith" => $"\t{value}",
                        "eq" or "contains" or _ => value }, maxResults: MaxResults)
                        // "eq" for our special "SearchString" actually means "contains" (used to send substring search)
                    .Select(i => new BusinessRegister(i) { SearchString = value }),

            _ => []
        };
    }

    static bool TryParseFilter(FilterQueryOption? filter, out ParsedFilter parsed)
    {
        parsed = default;

        var expression = filter?.FilterClause?.Expression;
        if (expression is null) return false;
        
        switch (expression)
        {
            case BinaryOperatorNode
            {
                OperatorKind: BinaryOperatorKind.Equal,
                Left: var left,
                Right: ConstantNode { Value: string value }
            } when TryGetPropertyName(left, out var propertyName):
                {
                    parsed = new ParsedFilter("eq", propertyName!.ToLower(), value);
                    return true;
                }

            case SingleValueFunctionCallNode
            {
                Name: string name,
                Parameters: var parameters
            } when name.ToLower() is "contains" or "startswith":
                {
                    var args = parameters?.ToList();
                    if (args is [var propertyNode, ConstantNode { Value: string value }] &&
                        TryGetPropertyName(propertyNode, out var propertyName))
                    {
                        parsed = new ParsedFilter(name.ToLower(), propertyName!.ToLower(), value);
                        return true;
                    }

                    return false;
                }

            default:
                return false;
        }
    }

    static bool TryGetPropertyName(QueryNode node, out string? propertyName)
    {
        propertyName = node switch
        {
            SingleValuePropertyAccessNode { Property: var p } => p.Name,
            ConvertNode { Source: SingleValuePropertyAccessNode { Property: var p } } => p.Name,
            _ => null
        };

        return propertyName is not null;
    }
}

public class BusinessRegister
{
    ABR abr;
    public BusinessRegister(ABR abr) => this.abr = abr;

    public string ABN { get => abr.ABN; set { } }
    public string Status { get => abr.Status; set { } }

    [Column(TypeName = "date")]
    public DateTime? StatusFromDate { get => ParseDate(abr.StatusFromDate); set { } }
    public string ACN { get => abr.ACN; set { } }
    public string Postcode { get => abr.Postcode; set { } }
    public string State { get => abr.State; set { } }
    public string EntityType { get => abr.EntityType; set { } }
    public string NameType { get => abr.NameType; set { } }
    public string IndGivenName { get => abr.IndGivenName; set { } }
    public string IndFamilyName { get => abr.IndFamilyName; set { } }
    public string IndTitle { get => ""; set { } }
    public string NonIndName { get => abr.NonIndName; set { } }
    public string GSTStatus { get => ""; set { } }

    [Column(TypeName = "date")]
    public DateTime? GSTStatusFromDate { get => null; set { } }
    public string Name { get => abr.Name.ToString().Trim(); set { } } // For searching (combining fields)
    [Key]
    public string Id { get => abr.ID; set { } }

    public string SearchString { get; set; } = "";

    DateTime? ParseDate(string? date) => !string.IsNullOrWhiteSpace(date)
        ? DateTime.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null
        : null;  
}

static class ODataExtensions
{
    extension(WebApplication app)
    {
        public void MapODataBusinessRegister()
        {
            app.Select().Filter().OrderBy().MaxTop(30001).Count().SkipToken().Expand();
            app.MapODataRoute("odata", "odata", GetEdmModel());

            static IEdmModel GetEdmModel()
            {
                var builder = new ODataConventionModelBuilder();
                builder.EntitySet<BusinessRegister>("BusinessRegister");
                return builder.GetEdmModel();
            }
        }
    }
}