// See LICENSE.txt for MIT.
using EntityResult = (
    System.Collections.Generic.List<DataCoreLib.ABR> ABR,
    System.Collections.Generic.List<DataCoreLib.ACNC> ACNC,
    System.Collections.Generic.List<DataCoreLib.BusinessName> BusinessName,
    System.Collections.Generic.List<DataCoreLib.TM> TM,
    System.Collections.Generic.List<DataCoreLib.Company> Company
    );
namespace DataAPI;

static class LookupExtension
{
    extension (EntityResult res)
    {
        // Standard JSON response format returned from most APIs
        public object ToResponse() => new
        {
            ABR = res.ABR.Select(i => i.ToObject()),
            Company = res.Company.Select(i => i.ToObject()),
            BusinessName = res.BusinessName.Select(i => i.ToObject()),
            Trademark = res.TM.Select(i => i.ToObject()),
            ACNC = res.ACNC.Select(i => i.ToObject())
        };  
    }

    extension (Database)
    {
        public static EntityResult LookupByName(string search, int maxResults = 30)
        {
            search = search.ToUpper();
            return (
                [.. Database.ABR.Search(search, maxResults)],
                [.. Database.ACNC.Search(search, maxResults)],
                [.. Database.BusinessName.Search(search, maxResults)],
                [.. Database.TM.Search(search, maxResults)],
                [.. Database.Company.Search(search, maxResults)]
            );
        }

        /// <summary>
        /// This is used by the API to perform lookup via ID (ACN, ABN or Trademark Application Number)
        /// </summary>
        /// <param name="id">ABN, ACN, Trademark Number, StateNum</param>
        public static EntityResult LookupById(string id, int maxResults = 30)
        {
            id = id.ToUpper().Replace(" ", "").Trim();

            string? abn = null, acn = null, appNum = null, stateNum = null;

            if (id.All(c => char.IsDigit(c)))
            {
                abn = id.Length == 11 ? id : null;     // All ABNs
                acn = id.Length == 9 ? id : null;      // All ACNs
                appNum = id.Length <= 7 && !id.StartsWith("0") ? id : null; // All Trademark Application Numbers
                stateNum = id.Length is >= 4 and <= 8 ? id : null; // Some legacy state numbers (with only digits)
            }
            else
            {
                // Assume legacy state number due to non-digit characters
                stateNum = id.Replace("(", "").Replace(")", "").Trim();
                foreach (var state in new[] { "NSW", "VIC", "SA", "QLD", "TAS", "ACT", "NT", "WA" })
                {
                    if (stateNum.StartsWith(state) || stateNum.EndsWith(state)) stateNum = stateNum.Replace(state, "").Trim();
                }
            }

            // We just return nothing if we don't have a valid number
            if (string.IsNullOrWhiteSpace(appNum) && string.IsNullOrWhiteSpace(acn) && string.IsNullOrWhiteSpace(abn) && string.IsNullOrWhiteSpace(stateNum))
            {
                return ([], [], [], [], []);
            }

            // Create empty lists to hold main results
            (List<ABR> abr, List<TM> tm, List<ACNC> acnc, List<BusinessName> bn, List<Company> company) = ([], [], [], [], []);
            
            // Create empty lists to hold temporary stateNum and appNum results (to be merged into main results at end of method)
            (List<TM> tmAppNum, List<BusinessName> bnStateNum, List<Company> companyStateNum) = ([], [], []);

            // Search IP Australia (if it could be a trademark app num)
            if (!string.IsNullOrWhiteSpace(appNum))
            {
                // We deliberately only search for appNumber (not ABN) as we perform final TM ABN search at end.
                tmAppNum = [.. Database.SearchByPrimaryId<TM>(appNum, maxResults)];
                // Try to find ABN from search results if we dont already have it
                if (string.IsNullOrWhiteSpace(abn))
                {
                    abn = tmAppNum.Select(c => c.ABN.ToString()).FirstOrDefault(abn => !string.IsNullOrWhiteSpace(abn));
                }
            }

            // Search ASIC (if it could be a legacy state num)
            if (!string.IsNullOrWhiteSpace(stateNum))
            {
                // We deliberately only search for stateNum as we perform final Business Name ABN search at end.
                bnStateNum = [.. Database.SearchBusinessNameByStateNum(stateNum, maxResults)];
                // Try to find ABN from search results if we dont already have it
                if (string.IsNullOrWhiteSpace(abn))
                {
                    abn = bnStateNum.Select(c => c.ABN.ToString()).FirstOrDefault(abn => !string.IsNullOrWhiteSpace(abn));
                }

                // We deliberately only search for stateNum as we perform final Company ABN/ACN search at end.
                companyStateNum = [.. Database.SearchCompanyByStateNum(stateNum, maxResults)];
                // Try to find ABN and ACN from search results if we dont already have it
                if (string.IsNullOrWhiteSpace(abn))
                {
                    abn = companyStateNum.Select(c => c.ABN.ToString()).FirstOrDefault(abn => !string.IsNullOrWhiteSpace(abn));
                    acn = companyStateNum.Select(c => c.ACN.ToString()).FirstOrDefault(acn => !string.IsNullOrWhiteSpace(acn));
                }
            }

            // Trim to 9 digits to find company ACN if ABN was supplied (or derived)
            if (acn == null && abn?.IsValidABN() == true && abn?.Substring(2).IsValidACN() == true)
            {
                acn = abn.Substring(2);
            }
           
            // Search ASIC Company and ABR register if we have either ACN or ABN
            if (!string.IsNullOrWhiteSpace(acn) || !string.IsNullOrWhiteSpace(abn))
            {          
                company = [.. Database.SearchByBothIds<Company>(acn, abn, maxResults)];
                // Try to find ABN from search results if we dont already have it
                if (string.IsNullOrWhiteSpace(abn))
                {
                    abn = company.Select(c => c.ABN.ToString()).FirstOrDefault(abn => !string.IsNullOrWhiteSpace(abn));
                }
            
                abr = [.. Database.SearchByBothIds<ABR>(abn, acn, maxResults)];
                // Try to find ABN from search results if we dont already have it
                if (string.IsNullOrWhiteSpace(abn))
                {
                    abn = abr.Select(c => c.ABN.ToString()).FirstOrDefault(abn => !string.IsNullOrWhiteSpace(abn));
                }
            }

            // Perform remaining searches if we have the ABN
            if (!string.IsNullOrWhiteSpace(abn))
            {
                acnc = [.. Database.SearchByPrimaryId<ACNC>(abn, maxResults)];
                bn = [.. Database.SearchByPrimaryId<BusinessName>(abn, maxResults)]; 
                tm = [.. Database.SearchBySecondaryId<TM>(abn, maxResults)];
            }

            // Merge together any initial StateNum/AppNum search with the above ABN based searches
            bn = [.. bnStateNum.Union(bn).Take(maxResults)];
            tm = [.. tmAppNum.Union(tm).Take(maxResults)];
            company = [.. companyStateNum.Union(company).OrderByDescending(i => i.IsCurrent == "Y").Take(maxResults)];

            return (abr, acnc, bn, tm, company);
        }

        static IEnumerable<T> SearchByPrimaryId<T>(string id, int maxResults = 30) where T : IEntity
        {
            return Database.Get<T>().FullTextSearch(id, maxResults, SearchPredicate.Create(
                (in _) => (UTF8String)id,
                (in T entity, in UTF8String id) => entity.ID == id
            ));
        }

        static IEnumerable<T> SearchBySecondaryId<T>(string id, int maxResults = 30) where T : IEntity
        {
            return Database.Get<T>().FullTextSearch(id, maxResults, SearchPredicate.Create(
                (in _) => (UTF8String)id,
                (in T entity, in UTF8String id) => entity.SecondaryID == id
            ));
        }


        static IEnumerable<Company> SearchCompanyByStateNum(string id, int maxResults = 30)
        {
            return Database.Get<Company>().FullTextSearch(id, maxResults, SearchPredicate.Create(
                (in _) => (UTF8String)id,
                (in Company entity, in UTF8String id) => entity.StateNum == id
            ));
        }

        static IEnumerable<BusinessName> SearchBusinessNameByStateNum(string id, int maxResults = 30)
        {
            return Database.Get<BusinessName>().FullTextSearch(id, maxResults, SearchPredicate.Create(
                (in _) => (UTF8String)id,
                (in BusinessName entity, in UTF8String id) => entity.StateNum == id
            ));
        }

        /// <summary>
        /// This function allows searching of the ASIC (Company) or ABR Register supplying both ABN and ACN.  
        /// The feature works on the assumption that the supplied ACN will be a substring of the supplied ABN
        /// </summary>
        /// <param name="primaryId">Primary ID</param>
        /// <param name="secondaryId">Secondary ID</param>
        /// <param name="maxResults">Now many results to return</param>
        static IEnumerable<T> SearchByBothIds<T>(string? primaryId, string? secondaryId, int maxResults = 30) where T : IEntity
        {
            var textSearch = (!string.IsNullOrWhiteSpace(primaryId), !string.IsNullOrWhiteSpace(secondaryId)) switch
            {
                (false, false) => null,
                (true, false) => primaryId,
                (false, true) => secondaryId,
                (true, true) => primaryId!.Contains(secondaryId!) ? secondaryId : primaryId
            };
            // Return immediately if we have nothing to search
            if (textSearch is null) return [];
            // Otherwise perform search
            return Database.Get<T>().FullTextSearch(textSearch, maxResults, SearchPredicate.Create(
                (in _) => new SearchId { PrimaryId = primaryId ?? "", SecondaryId = secondaryId ?? "" },
                (in T entity, in SearchId ids) => 
                    !entity.ID.IsNullOrWhiteSpace() && entity.ID == ids.PrimaryId || 
                    !entity.SecondaryID.IsNullOrWhiteSpace() && entity.SecondaryID == ids.SecondaryId
            ));
        }
    }

    // This private struct is used internally inside the SearchByBothIds method to allow searching by both ACN and ABN
    private ref struct SearchId
    {
        public UTF8String PrimaryId;
        public UTF8String SecondaryId;
    }
}