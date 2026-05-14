// See LICENSE.txt for MIT.
namespace DataAPI;

static class EntityExtension
{
    extension (ABR item)
    {
        internal object ToObject() => new { 
            ID = item.ID.ToString(),
            Name = item.Name.ToString()?.Trim('\t').Trim().Replace('\t', ' '), 
            ABN = item.ABN.ToString(), 
            Status = item.Status.ToString(), 
            StatusFromDate = item.StatusFromDate.ToString(), 
            ASICNumber = item.ACN.ToString(), 
            Postcode = item.Postcode.ToString(), 
            State = item.State.ToString(), 
            EntityType = item.EntityType.ToString(), 
            NameType = item.NameType.ToString(), 
            IndGivenName = item.IndGivenName.ToString(), 
            IndFamilyName = item.IndFamilyName.ToString(), 
            IndTitle = "", 
            NonIndName = item.NonIndName.ToString(), 
            GstStatus = "", 
            GSTStatusFromDate = "" 
        };
    }

    extension (ACNC item)
    {
        internal object ToObject() => new { 
            ID = item.ID.ToString(), 
            ABN = item.ABN.ToString(), 
            Name = item.Name.ToString(), 
            OtherName = item.OtherName.ToString(), 
            Postcode = item.Postcode.ToString(), 
            State = item.State.ToString(), 
            Website = item.Website.ToString(), 
            RegDate = item.RegDate.ToString() 
        };
    }

    extension (BusinessName item)
    {
        internal object ToObject() => new { 
            ID = item.ID.ToString(), 
            Name = item.Name.ToString(), 
            Status = item.Status.ToString(), 
            RegDate = item.RegDate.ToString(), 
            CancelDate = item.CancelDate.ToString(), 
            RenewDate = "", 
            StateNum = item.StateNum.ToString(), 
            StateOfReg = item.StateOfReg.ToString(), 
            ABN = item.ABN.ToString() 
        };
    }

    extension (Company item)
    {
        internal object ToObject() => new { 
            ID = item.ID.ToString(), 
            Name = item.Name.ToString(), 
            ACN = item.ACN.ToString(), 
            Type = item.Type.ToString(), 
            Class = item.Class.ToString(), 
            SubClass = item.SubClass.ToString(), 
            Status = item.Status.ToString(), 
            RegDate = item.RegDate.ToString(), 
            /* DeregDate = DeregDate.ToString(),*/ 
            StateOfReg = item.StateOfReg.ToString(), 
            StateNum = item.StateNum.ToString(), 
            IsModified = item.IsModified.ToString(), 
            IsCurrent = item.IsCurrent.ToString(), 
            ABN = item.ABN.ToString(), 
            CurrentName = item.CurrentName.ToString(), 
            CurrentNameStartDate = item.CurrentNameStartDate.ToString() 
        };
    }

    extension (TM item)
    {
        internal object ToObject()
        {
            var date = DateTime.Now.ToString("yyyy-MM-dd");
            var trademark = item.Name.ToString();
            var specification = string.Join(",", item.GetClasses());
            var statusDetailCode = item.Status.ToString() is "ACCEPTED" or "PUBLISHED" or "PROTECTED"
                                 ? "100" : "400";
            var hasImage = trademark.EndsWith("(LOGO)") || trademark.StartsWith('(') && (trademark.Contains("IMAGE") || trademark.Contains("FANCY") || trademark.Contains("FIGURATIVE"))
                                 ? "Y" : "";

            return new
            {
                ID = item.ID.ToString(),
                Name = trademark,
                ApplicationNumber = item.ApplicationNumber.ToString(),
                ApplicationDate = item.ApplicationDate.ToString(),
                RegistrationNumber = item.ApplicationNumber.ToString(),
                // RegistrationDate = RegistrationDate.ToString(),
                OwnerText = item.Owner.ToString(),
                AgentText = "",
                StatusDetailCode = statusDetailCode,
                StatusDetailDate = date,
                TrademarkText = trademark,
                TrademarkDescription = "",
                HasImage = hasImage,
                Specification = specification,
                UpdateDate = date,
                CountryCode = "AU"
            };
        }
    }

    extension (DomainName item)
    {
        internal object ToObject() => new { 
            ID = item.ID.ToString(), 
            Name = item.Name.ToString()
        };
    }
}