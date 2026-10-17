using Dgp.Api.Domain;
using Dgp.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Data;

/// <summary>
/// Demo data for development and the GP2 demonstration: the three personas from the report,
/// FCIT labs with assets and QR labels, a starter knowledge base, and a few sample tickets and bookings.
/// Runs only when the database has no users. Demo accounts share <see cref="DemoPassword"/>; never enable seeding in production.
/// </summary>
public static class SeedData
{
    public const string DemoPassword = "Demo@12345";

    public static async Task RunAsync(AppDbContext db, SlaPolicy sla, TimeProvider clock)
    {
        if (await db.Users.AnyAsync()) return;
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = AuthService.HashPassword(DemoPassword);

        User U(string username, string name, UserRole role, string dept) => new()
        {
            Username = username, FullName = name, Email = $"{username}@kau.edu.sa", PasswordHash = hash, Role = role, Department = dept,
        };
        var faisal = U("student1", "Faisal Al-Qahtani", UserRole.Student, "Information Systems");
        var noura = U("student2", "Noura Al-Ghamdi", UserRole.Student, "Computer Science");
        var rawan = U("academic1", "Dr. Rawan Al-Mutairi", UserRole.AcademicStaff, "Information Systems");
        var khalid = U("academic2", "Dr. Khalid Al-Zahrani", UserRole.AcademicStaff, "Information Technology");
        var fahad = U("tech1", "Fahad Al-Harbi", UserRole.TechnicalStaff, "Technical Environment Unit");
        var sara = U("tech2", "Sara Al-Otaibi", UserRole.TechnicalStaff, "Technical Environment Unit");
        db.Users.AddRange(faisal, noura, rawan, khalid, fahad, sara);

        LabFacility F(string code, string name, string room, FacilityType type, int cap, bool bookable = true) => new()
        {
            Code = code, Name = name, Building = "FCIT Building", Room = room, Type = type, Capacity = cap, IsBookable = bookable, ReadinessUpdatedAt = now,
        };
        var lab101 = F("LAB-101", "Programming Lab 1", "101", FacilityType.ComputerLab, 40);
        var lab102 = F("LAB-102", "Networks Lab", "102", FacilityType.ComputerLab, 30);
        var lab201 = F("LAB-201", "Information Systems Lab", "201", FacilityType.ComputerLab, 35);
        var cls110 = F("CLS-110", "Classroom 110", "110", FacilityType.Classroom, 50);
        var hallA = F("HALL-A", "Lecture Hall A", "G01", FacilityType.LectureHall, 150);
        var mtg1 = F("MTG-1", "Faculty Meeting Room", "305", FacilityType.MeetingRoom, 16);
        var srv = F("SRV-1", "Server Room", "B02", FacilityType.Other, 0, bookable: false);
        lab102.Readiness = ReadinessStatus.Degraded;
        lab102.ReadinessNote = "Two PCs awaiting replacement power supplies.";
        var facilities = new[] { lab101, lab102, lab201, cls110, hallA, mtg1, srv };
        db.Facilities.AddRange(facilities);

        Asset A(string tag, string name, TicketCategory cat, LabFacility f, string serial) => new()
        {
            Tag = tag, Name = name, Category = cat, Facility = f, SerialNumber = serial, InstalledAt = now.AddYears(-2), CreatedAt = now,
        };
        var proj101 = A("PRJ-101", "Epson EB-L630U Projector", TicketCategory.Projector, lab101, "EPS-L630-0911");
        var proj110 = A("PRJ-110", "BenQ LU930 Projector", TicketCategory.Projector, cls110, "BNQ-930-4410");
        var projHall = A("PRJ-HA1", "Panasonic PT-RZ120 Projector", TicketCategory.Projector, hallA, "PAN-RZ120-0077");
        var pc10101 = A("PC-101-01", "Dell OptiPlex 7010 (Seat 1)", TicketCategory.LabPC, lab101, "DL7010-55A1");
        var pc10102 = A("PC-101-02", "Dell OptiPlex 7010 (Seat 2)", TicketCategory.LabPC, lab101, "DL7010-55A2");
        var pc10207 = A("PC-102-07", "HP EliteDesk 800 (Seat 7)", TicketCategory.LabPC, lab102, "HP800-2207");
        var pc10208 = A("PC-102-08", "HP EliteDesk 800 (Seat 8)", TicketCategory.LabPC, lab102, "HP800-2208");
        var prn201 = A("PRN-201", "HP LaserJet M507 Printer", TicketCategory.Printer, lab201, "HPM507-8812");
        var ap1 = A("AP-1F-01", "Cisco Catalyst 9120 Access Point (1st floor)", TicketCategory.Network, lab101, "CS9120-1F01");
        var ap2 = A("AP-2F-01", "Cisco Catalyst 9120 Access Point (2nd floor)", TicketCategory.Network, lab201, "CS9120-2F01");
        pc10207.Readiness = ReadinessStatus.NotReady;
        pc10208.Readiness = ReadinessStatus.NotReady;
        var assets = new[] { proj101, proj110, projHall, pc10101, pc10102, pc10207, pc10208, prn201, ap1, ap2 };
        db.Assets.AddRange(assets);
        await db.SaveChangesAsync();

        // Deterministic demo codes so printed labels in the report stay valid after a reseed.
        foreach (var a in assets)
            db.QrCodes.Add(new QrCode { Code = $"a-{a.Tag.ToLowerInvariant()}", EntityType = QrEntityType.Asset, AssetId = a.Id });
        foreach (var f in facilities)
            db.QrCodes.Add(new QrCode { Code = $"f-{f.Code.ToLowerInvariant()}", EntityType = QrEntityType.Facility, FacilityId = f.Id });

        KnowledgeArticle K(string title, TicketCategory cat, string keywords, params string[] steps) => new()
        {
            Title = title, Category = cat, SymptomKeywords = keywords, Steps = string.Join("\n", steps), Author = fahad, CreatedAt = now, LastReviewedAt = now,
        };
        db.KnowledgeArticles.AddRange(
            K("Wi-Fi keeps disconnecting (KAU-Wireless)", TicketCategory.Network,
                "wifi, wi-fi, wireless, disconnect, dropping, drops, connection, internet, kau-wireless, eduroam, انترنت, واي فاي",
                "Open Wi-Fi settings and choose \"Forget\" on KAU-Wireless.",
                "Reconnect and sign in with your university username (without @kau.edu.sa) and password.",
                "If you are on a laptop, turn off battery saver; it can put the Wi-Fi card to sleep.",
                "Move closer to the corridor if you are at the back of the lab — the access point is by the door.",
                "If it still drops every few minutes, tell me which room you are in so a technician can check the access point."),
            K("Projector shows \"No Signal\" / wrong input", TicketCategory.Projector,
                "projector, no signal, input, hdmi, display, screen, blank, source, بروجكتر",
                "Check that the HDMI cable is firmly connected to both the laptop and the wall/table plate.",
                "Press the \"Source\" or \"Input\" button on the remote or wall panel and select HDMI 1.",
                "On Windows press Win + P and choose \"Duplicate\"; on macOS open Displays and enable mirroring.",
                "Unplug and reconnect the HDMI cable once the laptop is awake.",
                "If there is still no image, try the spare cable in the lectern drawer."),
            K("Projector image is dim, blurry or flickering", TicketCategory.Projector,
                "projector, dim, blurry, flicker, flickering, focus, colour, color",
                "Use the remote to run Auto Adjust / Auto Setup.",
                "Adjust focus with the ring on the lens or the Focus button.",
                "Make sure Eco mode is off in the projector menu.",
                "If the image flickers, replace the HDMI cable or use the lectern PC instead of a laptop."),
            K("Cannot log in to the student portal / ODUS", TicketCategory.Login,
                "login, log in, portal, password, odus, account, locked, sign in, error, دخول",
                "Make sure Caps Lock is off and that you are using your university ID, not your email.",
                "Clear the browser cache or try a private/incognito window.",
                "If you see \"account locked\", wait 15 minutes before trying again.",
                "Reset your password through the official KAU password reset page from the university website.",
                "Never share your password with anyone, including technical staff."),
            K("Lab PC will not start or freezes on boot", TicketCategory.LabPC,
                "pc, computer, boot, start, freeze, frozen, black screen, power, turn on, جهاز",
                "Check that the power cable and monitor cable are connected and the monitor is on.",
                "Hold the power button for 10 seconds to force shutdown, wait 5 seconds, then press it once.",
                "If Windows shows \"Preparing automatic repair\", let it run once without interrupting.",
                "If the PC still does not start, use another seat and note the seat number on the label."),
            K("Printing does not come out of the lab printer", TicketCategory.Printer,
                "printer, print, printing, queue, paper, jam, toner, طابعة",
                "Make sure you selected the printer named on the label (for example PRN-201) and not \"Microsoft Print to PDF\".",
                "Check the printer display for a paper jam or empty tray and follow the on-screen steps.",
                "Open the print queue on your PC, cancel stuck jobs, and print again.",
                "Large PDFs can take a minute; wait before sending again to avoid duplicate jobs."),
            K("Required software missing on a lab PC", TicketCategory.Software,
                "software, install, missing, application, program, license, visual studio, برنامج",
                "Search the Start menu; lab software is often under the \"FCIT Apps\" folder.",
                "Log out and log in again — some applications are deployed at login.",
                "If the software is still missing, create a ticket with the course code and software name so it can be installed on the lab image."));

        await db.SaveChangesAsync();

        // ---- Sample tickets across lifecycle states, so dashboards have something to show ----
        Ticket T(User requester, string title, string desc, TicketCategory cat, TicketPriority pr, LabFacility? f, Asset? a, double hoursAgo)
        {
            var t = new Ticket
            {
                Title = title, Description = desc, Category = cat, Priority = pr, Requester = requester, Facility = f ?? a?.Facility, Asset = a,
                CreatedAt = now.AddHours(-hoursAgo), UpdatedAt = now.AddHours(-hoursAgo), Number = $"SEED-{Guid.NewGuid():N}"[..24],
            };
            sla.ApplyDueDates(t);
            t.Updates.Add(new TicketUpdate { Author = requester, Type = TicketUpdateType.Created, ToStatus = TicketStatus.New, Note = "Ticket submitted.", CreatedAt = t.CreatedAt });
            return t;
        }

        void Move(Ticket t, User by, TicketStatus to, double hoursAgo, string? note = null)
        {
            var at = now.AddHours(-hoursAgo);
            t.Updates.Add(new TicketUpdate { Author = by, Type = TicketUpdateType.StatusChange, FromStatus = t.Status, ToStatus = to, Note = note, CreatedAt = at });
            t.Status = to;
            t.UpdatedAt = at;
            if (to == TicketStatus.Assigned) { t.Assignee = by; t.AssignedAt = at; }
            if (to == TicketStatus.InProgress) { t.Assignee ??= by; t.FirstResponseAt ??= at; }
            if (to == TicketStatus.Resolved) { t.ResolutionSummary = note; t.ResolvedAt = at; t.FirstResponseAt ??= at; }
            if (to == TicketStatus.Closed) t.ClosedAt = at;
        }

        var t1 = T(faisal, "Projector in Lab 101 shows no signal", "HDMI connected but projector says No Signal. Tried Win+P.", TicketCategory.Projector, TicketPriority.High, null, proj101, 2);
        var t2 = T(rawan, "PC seat 7 in Networks Lab does not boot", "Black screen, fans spin. Needed for Thursday's lab.", TicketCategory.LabPC, TicketPriority.Medium, null, pc10207, 30);
        Move(t2, fahad, TicketStatus.Assigned, 29);
        Move(t2, fahad, TicketStatus.InProgress, 26, "Power supply suspected; replacement ordered.");
        var t3 = T(noura, "Printer PRN-201 paper jam", "Paper jam light stays on after clearing.", TicketCategory.Printer, TicketPriority.Low, null, prn201, 72);
        Move(t3, sara, TicketStatus.Assigned, 70);
        Move(t3, sara, TicketStatus.InProgress, 69);
        Move(t3, sara, TicketStatus.Resolved, 66, "Removed torn paper from fuser area and replaced pickup roller.");
        Move(t3, noura, TicketStatus.Closed, 60, "Requester confirmed the resolution.");
        t3.Feedback = new TicketFeedback { Rating = 5, Comment = "Fixed quickly, thank you!", CreatedAt = now.AddHours(-60) };
        var t4 = T(khalid, "Wi-Fi drops in Lecture Hall A", "Connection drops every 5 minutes during lectures.", TicketCategory.Network, TicketPriority.High, hallA, null, 120);
        Move(t4, fahad, TicketStatus.Assigned, 119);
        Move(t4, fahad, TicketStatus.InProgress, 118);
        Move(t4, fahad, TicketStatus.Resolved, 100, "Access point channel changed to reduce interference; monitored for 2 hours.");
        var t5 = T(faisal, "Visual Studio missing on Lab 201 PCs", "CPIS-334 needs Visual Studio 2022; not found on seats 1–10.", TicketCategory.Software, TicketPriority.Medium, lab201, null, 8);
        var t6 = T(rawan, "Projector in Classroom 110 flickers", "Image flickers every few seconds with the lectern PC.", TicketCategory.Projector, TicketPriority.Medium, null, proj110, 200);
        Move(t6, sara, TicketStatus.Assigned, 199);
        Move(t6, sara, TicketStatus.InProgress, 190);
        Move(t6, sara, TicketStatus.Resolved, 180, "Replaced faulty HDMI cable in the lectern.");
        Move(t6, rawan, TicketStatus.Closed, 175, "Requester confirmed the resolution.");
        t6.Feedback = new TicketFeedback { Rating = 4, CreatedAt = now.AddHours(-175) };
        var tickets = new[] { t1, t2, t3, t4, t5, t6 };
        db.Tickets.AddRange(tickets);
        await db.SaveChangesAsync();
        foreach (var t in tickets) t.Number = $"TCK-{t.CreatedAt:yyyy}-{t.Id:D5}";

        db.MaintenanceRecords.Add(new MaintenanceRecord { Asset = prn201, TicketId = t3.Id, PerformedBy = sara, PerformedAt = now.AddHours(-66), Description = $"{t3.Number}: replaced pickup roller." });
        db.MaintenanceRecords.Add(new MaintenanceRecord { Asset = proj110, TicketId = t6.Id, PerformedBy = sara, PerformedAt = now.AddHours(-180), Description = $"{t6.Number}: replaced HDMI cable." });

        // ---- Sample bookings ----
        var nextSunday = now.Date.AddDays(((int)DayOfWeek.Sunday - (int)now.DayOfWeek + 7) % 7 + 7);
        Booking B(User requester, LabFacility f, DateTime start, double hours, string purpose, string? special, BookingStatus status, User? decider, string? reason) => new()
        {
            Requester = requester, Facility = f, StartAt = start, EndAt = start.AddHours(hours), Purpose = purpose, SpecialRequirements = special,
            Status = status, DecidedBy = decider, DecisionReason = reason, DecidedAt = decider is null ? null : now.AddHours(-1),
            CreatedAt = now.AddHours(-3), UpdatedAt = now.AddHours(-1), Number = $"SEED-{Guid.NewGuid():N}"[..24],
        };
        // Times are UTC: 05:00 UTC = 08:00 in Jeddah.
        var b1 = B(rawan, lab201, nextSunday.AddHours(5), 2, "CPIS-334 lab session", null, BookingStatus.Approved, fahad, "Lab available and ready.");
        var b2 = B(khalid, hallA, nextSunday.AddDays(1).AddHours(7), 3, "CPIT-499 project presentations", "Wireless microphone and recording", BookingStatus.Requested, null, null);
        var b3 = B(rawan, lab102, nextSunday.AddDays(2).AddHours(6), 2, "Networking workshop", null, BookingStatus.Rejected, sara, "Two PCs are out of service this week; please use LAB-101 instead.");
        var bookings = new[] { b1, b2, b3 };
        db.Bookings.AddRange(bookings);
        await db.SaveChangesAsync();
        foreach (var b in bookings)
        {
            b.Number = $"BKG-{b.CreatedAt:yyyy}-{b.Id:D5}";
            db.BookingHistory.Add(new BookingHistory { Booking = b, Actor = b.Requester, Action = "Requested", CreatedAt = b.CreatedAt });
            if (b.DecidedBy is not null)
                db.BookingHistory.Add(new BookingHistory { Booking = b, Actor = b.DecidedBy, Action = b.Status.ToString(), Details = b.DecisionReason, CreatedAt = b.DecidedAt!.Value });
        }

        db.AuditLogs.Add(new AuditLog { Action = "system.seed", EntityType = "System", Details = "Demo data created." });
        await db.SaveChangesAsync();
    }
}
