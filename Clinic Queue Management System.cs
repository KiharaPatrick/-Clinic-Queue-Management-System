using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace ClinicQueueApp
{
    enum ApptStatus { Pending, Called, Attended, Cancelled }

    class Patient
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    class Appointment
    {
        public int Id { get; set; }
        public int PatientId { get; set; }
        public DateTime ScheduledAt { get; set; }
        public ApptStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? Notes { get; set; }
    }

    class Program
    {
        static List<Patient> patients = new();
        static List<Appointment> appts = new();
        static int nextPatientId = 1;
        static int nextApptId = 1;

        static void Main()
        {
            Console.Title = "Clinic Queue Management — Console";
            SeedSampleData();

            while (true)
            {
                Console.Clear();
                Console.WriteLine("=== Clinic Queue Management ===");
                Console.WriteLine("1. Register patient & book appointment");
                Console.WriteLine("2. Book appointment (existing patient)");
                Console.WriteLine("3. View queue (today)");
                Console.WriteLine("4. Call next patient");
                Console.WriteLine("5. Attend next patient");
                Console.WriteLine("6. Reschedule appointment");
                Console.WriteLine("7. Cancel appointment");
                Console.WriteLine("8. View summary (today)");
                Console.WriteLine("9. List all patients");
                Console.WriteLine("0. Exit");
                Console.Write("\nChoose an option: ");
                var choice = (Console.ReadLine() ?? "").Trim();

                switch (choice)
                {
                    case "1": RegisterAndBook(); break;
                    case "2": BookExisting(); break;
                    case "3": ViewQueue(); break;
                    case "4": CallNext(); break;
                    case "5": AttendNext(); break;
                    case "6": Reschedule(); break;
                    case "7": CancelAppointment(); break;
                    case "8": ShowSummary(); break;
                    case "9": ListPatients(); break;
                    case "0": Console.WriteLine("Goodbye!"); return;
                    default: Console.WriteLine("Invalid option."); Pause(); break;
                }
            }
        }

        static void SeedSampleData()
        {
            // optional sample data so UI isn't empty
            var p1 = new Patient { Id = nextPatientId++, Name = "Alice Mwangi", Phone = "0711000001", CreatedAt = DateTime.Now };
            var p2 = new Patient { Id = nextPatientId++, Name = "John Otieno", Phone = "0711000002", CreatedAt = DateTime.Now };
            patients.AddRange(new[] { p1, p2 });

            var now = RoundUpToNearestMinutes(DateTime.Now, 5);
            appts.Add(new Appointment { Id = nextApptId++, PatientId = p1.Id, ScheduledAt = now.AddMinutes(10), Status = ApptStatus.Pending, CreatedAt = DateTime.Now, Notes = "General consult" });
            appts.Add(new Appointment { Id = nextApptId++, PatientId = p2.Id, ScheduledAt = now.AddMinutes(25), Status = ApptStatus.Pending, CreatedAt = DateTime.Now, Notes = "Follow-up" });
        }

        static void RegisterAndBook()
        {
            Console.Clear();
            Console.WriteLine("=== Register & Book ===");
            Console.Write("Patient full name: ");
            var name = (Console.ReadLine() ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)) { Console.WriteLine("Name required."); Pause(); return; }

            Console.Write("Phone number: ");
            var phone = (Console.ReadLine() ?? "").Trim();

            var patient = new Patient { Id = nextPatientId++, Name = name, Phone = phone, CreatedAt = DateTime.Now };
            patients.Add(patient);

            var scheduled = AskForScheduleOrAuto();
            if (scheduled == null) return;

            var appt = new Appointment
            {
                Id = nextApptId++,
                PatientId = patient.Id,
                ScheduledAt = scheduled.Value,
                Status = ApptStatus.Pending,
                CreatedAt = DateTime.Now
            };
            appts.Add(appt);

            Console.WriteLine($"\nRegistered {patient.Name} (ID: {patient.Id}). Appointment set at {appt.ScheduledAt:yyyy-MM-dd HH:mm} (Appt ID: {appt.Id})");
            Pause();
        }

        static void BookExisting()
        {
            Console.Clear();
            if (!patients.Any()) { Console.WriteLine("No patients registered yet."); Pause(); return; }
            Console.WriteLine("=== Book for Existing Patient ===");
            ListPatients();

            Console.Write("Enter patient ID: ");
            if (!int.TryParse(Console.ReadLine(), out var pid) || !patients.Any(p => p.Id == pid)) { Console.WriteLine("Invalid patient ID."); Pause(); return; }

            var scheduled = AskForScheduleOrAuto();
            if (scheduled == null) return;

            var appt = new Appointment
            {
                Id = nextApptId++,
                PatientId = pid,
                ScheduledAt = scheduled.Value,
                Status = ApptStatus.Pending,
                CreatedAt = DateTime.Now
            };
            appts.Add(appt);
            var patient = patients.First(p => p.Id == pid);
            Console.WriteLine($"\nAppointment booked for {patient.Name} at {appt.ScheduledAt:yyyy-MM-dd HH:mm} (Appt ID: {appt.Id})");
            Pause();
        }

        static DateTime? AskForScheduleOrAuto()
        {
            Console.Write("Enter appointment time (yyyy-MM-dd HH:mm) OR press Enter to auto-schedule: ");
            var input = (Console.ReadLine() ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(input))
            {
                if (!DateTime.TryParseExact(input, new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "yyyy-MM-dd", "HH:mm", "H:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                {
                    // fallback to general parse
                    if (!DateTime.TryParse(input, out dt))
                    {
                        Console.WriteLine("Couldn't parse date/time. Use formats like '2025-09-10 14:30' or '14:30' (today).");
                        Pause();
                        return null;
                    }
                }

                if (dt < DateTime.Now.AddMinutes(-5)) { Console.WriteLine("Cannot schedule an appointment in the past."); Pause(); return null; }
                return dt;
            }
            else
            {
                var slot = NextAvailableSlot();
                return slot;
            }
        }

        static DateTime NextAvailableSlot()
        {
            var today = DateTime.Now.Date;
            var last = appts.Where(a => a.ScheduledAt.Date == today && a.Status != ApptStatus.Cancelled)
                            .OrderBy(a => a.ScheduledAt)
                            .LastOrDefault();

            var slot = RoundUpToNearestMinutes(DateTime.Now, 5).AddMinutes(5); // small buffer
            if (last != null && last.ScheduledAt >= slot)
                slot = last.ScheduledAt.AddMinutes(15); // assume 15-min per patient

            // ensure slot is at least 5 minutes from now
            if (slot < DateTime.Now.AddMinutes(1)) slot = DateTime.Now.AddMinutes(5);

            return slot;
        }

        static DateTime RoundUpToNearestMinutes(DateTime dt, int minutes)
        {
            if (minutes <= 0) return dt;
            var ticks = TimeSpan.TicksPerMinute * minutes;
            var delta = dt.Ticks % ticks;
            if (delta == 0) return new DateTime(dt.Ticks, dt.Kind);
            return new DateTime(dt.Ticks + (ticks - delta), dt.Kind);
        }

        static void ViewQueue()
        {
            Console.Clear();
            var today = DateTime.Now.Date;
            var list = appts.Where(a => a.ScheduledAt.Date == today && a.Status != ApptStatus.Cancelled)
                            .OrderBy(a => a.ScheduledAt)
                            .ToList();

            if (!list.Any()) { Console.WriteLine("No appointments for today."); Pause(); return; }

            Console.WriteLine("ID  Time       Name                      Phone         Status");
            Console.WriteLine("--- ---------- ------------------------- ------------- --------");
            foreach (var a in list)
            {
                var p = patients.FirstOrDefault(x => x.Id == a.PatientId);
                var name = p?.Name ?? "[unknown]";
                var phone = p?.Phone ?? "-";
                Console.WriteLine($"{a.Id,-3} {a.ScheduledAt:HH:mm}    {name,-25} {phone,-13} {a.Status}");
            }
            Pause();
        }

        static void CallNext()
        {
            Console.Clear();
            var today = DateTime.Now.Date;
            var next = appts.Where(a => a.ScheduledAt.Date == today && a.Status == ApptStatus.Pending)
                            .OrderBy(a => a.ScheduledAt)
                            .FirstOrDefault();

            if (next == null) { Console.WriteLine("No pending appointments to call."); Pause(); return; }

            next.Status = ApptStatus.Called;
            var p = patients.FirstOrDefault(x => x.Id == next.PatientId);
            Console.WriteLine($"Called: {p?.Name ?? "Unknown"} (Appt {next.Id}) scheduled at {next.ScheduledAt:HH:mm}.");
            Console.WriteLine($"[SIMULATION] -> Would send SMS to: {p?.Phone ?? "-"}");
            Pause();
        }

        static void AttendNext()
        {
            Console.Clear();
            // prioritize Called, otherwise earliest Pending
            var today = DateTime.Now.Date;
            var next = appts.Where(a => a.ScheduledAt.Date == today && (a.Status == ApptStatus.Called || a.Status == ApptStatus.Pending))
                            .OrderBy(a => a.Status == ApptStatus.Called ? 0 : 1) // Called first
                            .ThenBy(a => a.ScheduledAt)
                            .FirstOrDefault();

            if (next == null) { Console.WriteLine("No appointments to attend."); Pause(); return; }

            next.Status = ApptStatus.Attended;
            var p = patients.FirstOrDefault(x => x.Id == next.PatientId);
            Console.WriteLine($"Attending: {p?.Name ?? "Unknown"} (Appt {next.Id}) scheduled at {next.ScheduledAt:HH:mm}.");
            Pause();
        }

        static void Reschedule()
        {
            Console.Clear();
            Console.Write("Enter appointment ID to reschedule: ");
            if (!int.TryParse(Console.ReadLine(), out var id)) { Console.WriteLine("Invalid ID."); Pause(); return; }

            var appt = appts.FirstOrDefault(a => a.Id == id);
            if (appt == null) { Console.WriteLine("Appointment not found."); Pause(); return; }
            if (appt.Status == ApptStatus.Attended) { Console.WriteLine("Cannot reschedule an attended appointment."); Pause(); return; }

            Console.Write($"Current time: {appt.ScheduledAt:yyyy-MM-dd HH:mm}. Enter new time (yyyy-MM-dd HH:mm): ");
            var input = (Console.ReadLine() ?? "").Trim();
            if (!DateTime.TryParseExact(input, new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "HH:mm", "H:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var newDt))
            {
                if (!DateTime.TryParse(input, out newDt)) { Console.WriteLine("Couldn't parse date/time."); Pause(); return; }
            }

            if (newDt < DateTime.Now.AddMinutes(-5)) { Console.WriteLine("Cannot set to past time."); Pause(); return; }
            appt.ScheduledAt = newDt;
            Console.WriteLine($"Appointment {appt.Id} rescheduled to {appt.ScheduledAt:yyyy-MM-dd HH:mm}");
            Pause();
        }

        static void CancelAppointment()
        {
            Console.Clear();
            Console.Write("Enter appointment ID to cancel: ");
            if (!int.TryParse(Console.ReadLine(), out var id)) { Console.WriteLine("Invalid ID."); Pause(); return; }

            var appt = appts.FirstOrDefault(a => a.Id == id);
            if (appt == null) { Console.WriteLine("Appointment not found."); Pause(); return; }

            appt.Status = ApptStatus.Cancelled;
            Console.WriteLine($"Appointment {id} cancelled.");
            Pause();
        }

        static void ShowSummary()
        {
            Console.Clear();
            var today = DateTime.Now.Date;
            var todays = appts.Where(a => a.ScheduledAt.Date == today).ToList();
            var total = todays.Count;
            var pending = todays.Count(a => a.Status == ApptStatus.Pending);
            var called = todays.Count(a => a.Status == ApptStatus.Called);
            var attended = todays.Count(a => a.Status == ApptStatus.Attended);
            var cancelled = todays.Count(a => a.Status == ApptStatus.Cancelled);

            Console.WriteLine("=== Today's Summary ===");
            Console.WriteLine($"Total appointments : {total}");
            Console.WriteLine($"Pending            : {pending}");
            Console.WriteLine($"Called             : {called}");
            Console.WriteLine($"Attended           : {attended}");
            Console.WriteLine($"Cancelled          : {cancelled}");
            Pause();
        }

        static void ListPatients()
        {
            Console.Clear();
            if (!patients.Any()) { Console.WriteLine("No patients."); Pause(); return; }
            Console.WriteLine("ID  Name                      Phone");
            Console.WriteLine("--- ------------------------- -------------");
            foreach (var p in patients)
            {
                Console.WriteLine($"{p.Id,-3} {p.Name,-25} {p.Phone}");
            }
            Pause();
        }

        static void Pause()
        {
            Console.WriteLine("\nPress Enter to continue...");
            Console.ReadLine();
        }
    }
}
