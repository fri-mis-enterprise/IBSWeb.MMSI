using System.Linq.Expressions;
using System.Reflection;
using IBS.DataAccess.MSAP.Repository.IRepository;
using IBS.DataAccess.MSAP.Repository.MasterFile.IRepository;
using IBS.DataAccess.MSAP.Repository.Msap.IRepository;
using IBS.Models.MSAP;
using IBS.Models.MSAP.MasterFile;
using IBS.Services.MSAP;
using IBS.Utility.MSAP.Constants;
using Microsoft.Extensions.Logging.Abstractions;

namespace Checks.MSAP
{
    internal static class ScheduleAuditFixCheck
    {
        public static async Task RunAsync()
        {
            await VerifyCalendarSummaryConflictParityUnderFilterAsync();
            await VerifyVoidedTicketsDoNotBlockScheduleEligibilityAsync();
            await VerifyRequiredTugCountTracksAssignedTugsAsync();
            Console.WriteLine("PASS: GetCalendarSummary conflict parity, voided-ticket eligibility, and RequiredTugCount sync verified.");
        }

        private static async Task VerifyCalendarSummaryConflictParityUnderFilterAsync()
        {
            var vesselA = new Vessel { VesselId = 1, VesselName = "MV Alpha" };
            var vesselB = new Vessel { VesselId = 2, VesselName = "MV Beta" };
            var port = new Port { PortId = 1, PortName = "Subic" };
            var term1 = new Terminal { TerminalId = 1, TerminalName = "Pier 1", PortId = 1 };
            var term2 = new Terminal { TerminalId = 2, TerminalName = "Pier 2", PortId = 1 };
            var s1 = new VesselSchedule
            {
                VesselScheduleId = 1,
                VesselId = 1,
                Vessel = vesselA,
                PortId = 1,
                Port = port,
                TerminalId = 1,
                Terminal = term1,
                PlannedStart = new DateTime(2026, 10, 16, 8, 0, 0),
                PlannedEnd = new DateTime(2026, 10, 16, 11, 0, 0),
                AssignedTugboatIds = "[1]",
                Status = MsapConstants.VesselScheduleStatus.Tentative
            };
            var s2 = new VesselSchedule
            {
                VesselScheduleId = 2,
                VesselId = 2,
                Vessel = vesselB,
                PortId = 1,
                Port = port,
                TerminalId = 2,
                Terminal = term2,
                PlannedStart = new DateTime(2026, 10, 16, 9, 0, 0),
                PlannedEnd = new DateTime(2026, 10, 16, 12, 0, 0),
                AssignedTugboatIds = "[1]",
                Status = MsapConstants.VesselScheduleStatus.Confirmed
            };

            var scheduleRepo = Proxy<IVesselScheduleRepository>((_, _) => Task.FromResult<IEnumerable<VesselSchedule>>([s1, s2]));
            var tugRepo = Proxy<ITugboatRepository>((_, _) => Task.FromResult<IEnumerable<Tugboat>>([new Tugboat { TugboatId = 1, TugboatName = "Tug One", TugboatNumber = "001" }]));
            var work = Proxy<IUnitOfWork>((method, _) => method.Name switch
            {
                "get_VesselSchedule" => scheduleRepo,
                "get_Tugboat" => tugRepo,
                _ => throw new InvalidOperationException($"Unexpected UoW call: {method.Name}")
            });

            var service = new VesselScheduleService(work, null!, NullLogger<VesselScheduleService>.Instance);
            var summary = await service.GetCalendarSummaryAsync(
                new DateTime(2026, 10, 16),
                new DateTime(2026, 10, 17),
                portId: 1,
                terminalId: 1,
                status: MsapConstants.VesselScheduleStatus.Tentative);

            Check(summary.TryGetValue("2026-10-16", out var day) && day.Total == 1 && day.Overlaps == 1,
                "GetCalendarSummaryAsync dropped tugboat overlap when filtered to one terminal/status.");
        }

        private static async Task VerifyVoidedTicketsDoNotBlockScheduleEligibilityAsync()
        {
            var voidedTicket = new DispatchTicket
            {
                DispatchTicketId = 99,
                CustomerOrderSlipId = 7,
                VesselScheduleServiceEntryId = 11,
                Status = MsapConstants.DispatchTicketStatus.Deleted,
                BillingId = null
            };
            var schedule = new VesselSchedule
            {
                VesselScheduleId = 5,
                CustomerOrderSlipId = 7,
                Status = MsapConstants.VesselScheduleStatus.Tentative,
                Revision = 1,
                ServiceEntries = [new VesselScheduleServiceEntry { VesselScheduleServiceEntryId = 11 }]
            };
            var cosRepo = Proxy<ICustomerOrderSlipRepository>((_, _) => Task.FromResult<CustomerOrderSlip?>(new CustomerOrderSlip
            {
                CustomerOrderSlipId = 7,
                Status = MsapConstants.CustomerOrderSlipStatus.Open
            }));
            var ticketRepo = Proxy<IDispatchTicketRepository>((_, args) =>
            {
                var predicate = ((Expression<Func<DispatchTicket, bool>>)args![0]!).Compile();
                return Task.FromResult(predicate(voidedTicket) ? voidedTicket : null);
            });
            var billingRepo = Proxy<IBillingRepository>((_, _) => Task.FromResult<Billing?>(null));
            var work = Proxy<IUnitOfWork>((method, _) => method.Name switch
            {
                "get_CustomerOrderSlip" => cosRepo,
                "get_DispatchTicket" => ticketRepo,
                "get_Billing" => billingRepo,
                _ => throw new InvalidOperationException($"Unexpected UoW call: {method.Name}")
            });

            var service = new VesselScheduleService(work, null!, NullLogger<VesselScheduleService>.Instance);
            var eligibility = await service.GetActionEligibilityAsync(schedule);
            Check(!eligibility.HasActiveTickets && eligibility.CanRevise,
                "Voided (Deleted) Dispatch Tickets must not block revising a schedule.");
        }

        private static async Task VerifyRequiredTugCountTracksAssignedTugsAsync()
        {
            var customer = Proxy<ICustomerRepository>((_, _) => Task.FromResult<Customer?>(new Customer { DefaultCosDiscountPercent = 0m }));
            var port = Proxy<IPortRepository>((_, _) => Task.FromResult<Port?>(new Port { PortName = "Manila" }));
            var vessel = Proxy<IVesselRepository>((_, _) => Task.FromResult<Vessel?>(new Vessel { VesselType = "LOCAL" }));
            var terminal = Proxy<ITerminalRepository>((_, _) => Task.FromResult<Terminal?>(new Terminal()));
            var tugs = Proxy<ITugboatRepository>((_, args) =>
            {
                var predicate = ((Expression<Func<Tugboat, bool>>)args![0]!).Compile();
                var all = new[] { new Tugboat { TugboatId = 1 }, new Tugboat { TugboatId = 2 } };
                return Task.FromResult<IEnumerable<Tugboat>>(all.Where(predicate).ToList());
            });
            var services = Proxy<IServiceRepository>((_, _) => Task.FromResult<IEnumerable<Service>>([]));
            var work = Proxy<IUnitOfWork>((method, _) => method.Name switch
            {
                "get_Customer" => customer,
                "get_Port" => port,
                "get_Vessel" => vessel,
                "get_Terminal" => terminal,
                "get_Tugboat" => tugs,
                "get_Service" => services,
                _ => throw new InvalidOperationException($"Unexpected UoW call: {method.Name}")
            });

            var service = new VesselScheduleService(work, null!, NullLogger<VesselScheduleService>.Instance);
            var validate = typeof(VesselScheduleService).GetMethod("ValidateAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var model = new VesselSchedule
            {
                VoyageNumber = "TUG-COUNT-1",
                CustomerId = 1,
                VesselId = 1,
                PortId = 1,
                TerminalId = 1,
                PlannedStart = new DateTime(2026, 10, 22, 8, 0, 0),
                PlannedEnd = new DateTime(2026, 10, 22, 10, 0, 0),
                Status = MsapConstants.VesselScheduleStatus.Cancelled,
                AssignedTugboatIds = "[1,2]"
            };
            var error = await (Task<string?>)validate.Invoke(service, [model, true, CancellationToken.None, false])!;
            Check(error == null && model.RequiredTugCount == 2, "RequiredTugCount did not sync to 2 assigned tugboats.");

            model.AssignedTugboatIds = null;
            error = await (Task<string?>)validate.Invoke(service, [model, true, CancellationToken.None, false])!;
            Check(error == null && model.RequiredTugCount == 1, "RequiredTugCount must floor at 1 when no tugboats are assigned.");
        }

        private static T Proxy<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
        {
            var proxy = DispatchProxy.Create<T, CollectionCheck.CheckProxy>();
            ((CollectionCheck.CheckProxy)(object)proxy).Handler = handler;
            return proxy;
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
