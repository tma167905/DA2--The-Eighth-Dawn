using System.Runtime.CompilerServices;

// Cho phép test truy cập internal (ARCHITECTURE §7, PLAN S1.1).
[assembly: InternalsVisibleTo("SevenDays.Tests.EditMode")]
[assembly: InternalsVisibleTo("SevenDays.Tests.PlayMode")]
