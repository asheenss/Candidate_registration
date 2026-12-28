namespace CandidateRegistration.API.Models;

/// <summary>Allowed values for the dropdown fields. Mirrored in the UI's candidate-options.ts.</summary>
public static class CandidateOptions
{
    public const string ImmediateNotice = "Immediate";
    public const string CurrentlyEmployed = "Currently Employed";
    public const string Unemployed = "Unemployed";
    public const string NewStatus = "New";

    /// <summary>What an administrator can decide. Sorting by status relies on this order.</summary>
    public static readonly IReadOnlyList<string> Statuses = ["Selected", "Shortlisted", NewStatus, "Rejected"];

    public static readonly IReadOnlyList<string> Genders = ["Male", "Female"];

    public static readonly IReadOnlyList<string> Nationalities =
    [
        "Afghanistan", "Albania", "Algeria", "Andorra", "Angola", "Antigua and Barbuda", "Argentina", "Armenia",
        "Australia", "Austria", "Azerbaijan", "Bahamas", "Bahrain", "Bangladesh", "Barbados", "Belarus",
        "Belgium", "Belize", "Benin", "Bhutan", "Bolivia", "Bosnia and Herzegovina", "Botswana", "Brazil",
        "Brunei", "Bulgaria", "Burkina Faso", "Burundi", "Cambodia", "Cameroon", "Canada", "Cape Verde",
        "Central African Republic", "Chad", "Chile", "China", "Colombia", "Comoros", "Congo", "Costa Rica",
        "Croatia", "Cuba", "Cyprus", "Czech Republic", "Democratic Republic of the Congo", "Denmark",
        "Djibouti", "Dominica", "Dominican Republic", "Ecuador", "Egypt", "El Salvador", "Equatorial Guinea",
        "Eritrea", "Estonia", "Eswatini", "Ethiopia", "Fiji", "Finland", "France", "Gabon", "Gambia", "Georgia",
        "Germany", "Ghana", "Greece", "Grenada", "Guatemala", "Guinea", "Guinea-Bissau", "Guyana", "Haiti",
        "Honduras", "Hong Kong", "Hungary", "Iceland", "India", "Indonesia", "Iran", "Iraq", "Ireland",
        "Israel", "Italy", "Ivory Coast", "Jamaica", "Japan", "Jordan", "Kazakhstan", "Kenya", "Kiribati",
        "Kosovo", "Kuwait", "Kyrgyzstan", "Laos", "Latvia", "Lebanon", "Lesotho", "Liberia", "Libya",
        "Liechtenstein", "Lithuania", "Luxembourg", "Macau", "Madagascar", "Malawi", "Malaysia", "Maldives",
        "Mali", "Malta", "Marshall Islands", "Mauritania", "Mauritius", "Mexico", "Micronesia", "Moldova",
        "Monaco", "Mongolia", "Montenegro", "Morocco", "Mozambique", "Myanmar", "Namibia", "Nauru", "Nepal",
        "Netherlands", "New Zealand", "Nicaragua", "Niger", "Nigeria", "North Korea", "North Macedonia",
        "Norway", "Oman", "Pakistan", "Palau", "Palestine", "Panama", "Papua New Guinea", "Paraguay", "Peru",
        "Philippines", "Poland", "Portugal", "Qatar", "Romania", "Russia", "Rwanda", "Saint Kitts and Nevis",
        "Saint Lucia", "Saint Vincent and the Grenadines", "Samoa", "San Marino", "Sao Tome and Principe",
        "Saudi Arabia", "Senegal", "Serbia", "Seychelles", "Sierra Leone", "Singapore", "Slovakia", "Slovenia",
        "Solomon Islands", "Somalia", "South Africa", "South Korea", "South Sudan", "Spain", "Sri Lanka",
        "Sudan", "Suriname", "Sweden", "Switzerland", "Syria", "Taiwan", "Tajikistan", "Tanzania", "Thailand",
        "Timor-Leste", "Togo", "Tonga", "Trinidad and Tobago", "Tunisia", "Turkey", "Turkmenistan", "Tuvalu",
        "Uganda", "Ukraine", "United Arab Emirates", "United Kingdom", "United States of America", "Uruguay",
        "Uzbekistan", "Vanuatu", "Vatican City", "Venezuela", "Vietnam", "Yemen", "Zambia", "Zimbabwe",
    ];

    /// <summary>In order of availability; sorting by notice period relies on this order.</summary>
    public static readonly IReadOnlyList<string> NoticePeriods =
        [ImmediateNotice, "15 Days", "30 Days", "45 Days", "60 Days", "90 Days", "More than 90 Days"];

    public static readonly IReadOnlyList<string> EmploymentStatuses =
        [CurrentlyEmployed, Unemployed, "Freelance", "Self Employed"];

    public static readonly IReadOnlyList<string> VisaStatuses =
        ["Employment Visa", "Family Visa", "Visit Visa", "Golden Visa", "Cancelled Visa", "Other"];

    public static readonly IReadOnlyList<string> JobLocations =
        ["Abu Dhabi", "Dubai", "Sharjah", "Ajman", "Umm Al Quwain", "Ras Al Khaimah", "Fujairah", "Remote", "Other"];

    public static readonly IReadOnlyList<string> Qualifications =
        ["High School", "Diploma", "Bachelor's Degree", "Master's Degree", "Doctorate", "Other"];
}
