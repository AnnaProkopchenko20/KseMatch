using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KSEMatch.Application.Models;
using KSEMatch.Infrastructure.Persistence;
using KSEMatch.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using KSEMatch.Application.Services.Implementation;

namespace KSEMatch.Web.IntegrationTests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KSEMATCH_TEST_POSTGRES")))
            Skip = "Set KSEMATCH_TEST_POSTGRES to a DEVELOPMENT owner connection; this test creates and removes its own isolated database.";
    }
}

public sealed class PostgresPersistenceTests
{
    [PostgresFact]
    public async Task RealPostgresMigratesHandlesConcurrentInterestsAndRestoresEncryptedKeys()
    {
        var adminConnection = Environment.GetEnvironmentVariable("KSEMATCH_TEST_POSTGRES")!;
        var databaseName = "ksematch_tests_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(adminConnection);
        await admin.OpenAsync();
        await using (var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", admin)) await command.ExecuteNonQueryAsync();
        var connection = new NpgsqlConnectionStringBuilder(adminConnection) { Database = databaseName, Pooling = false }.ConnectionString;
        var options = new DbContextOptionsBuilder<KseMatchDbContext>().UseNpgsql(connection).Options;
        try
        {
            await using var db = new KseMatchDbContext(options);
            await db.Database.MigrateAsync();
            await db.Database.MigrateAsync(); // Idempotent application of committed migrations.
            var store = new PostgresEventFlowStore(db); var now = DateTimeOffset.UtcNow;
            var user = await store.GetOrCreateUserAsync("https://accounts.google.com", "postgres-test", now);
            Assert.Equal(user.Id, (await store.GetOrCreateUserAsync("https://accounts.google.com", "postgres-test", now)).Id);
            await store.SaveProfileAsync(user.Id, new("Test person", "U012ABCDEF", true), now);
            var item = new CommunityEvent { Id = Guid.NewGuid(), Title = "PostgreSQL verification", Location = "Test only",
                StartsAt = now.AddDays(1), EndsAt = now.AddDays(1).AddHours(1), IsPublished = true };
            db.Events.Add(item); await db.SaveChangesAsync();
            var transitions = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            {
                await using var competing = new KseMatchDbContext(options);
                return await new PostgresEventFlowStore(competing).SetInterestAsync(user.Id, item.Id, true, now);
            }));
            Assert.Equal(1, transitions.Count(changed => changed));
            Assert.Single(await db.Interests.AsNoTracking().ToListAsync());
            Assert.Single(await db.UsageEvents.Where(x => x.Action == "interest_joined").ToListAsync());
            Assert.Equal(1, Assert.Single(await store.ListEventsAsync(user.Id, false, now)).InterestedCount);
            await store.SaveCheckInAsync(new() { UserId = user.Id, EventId = item.Id, Contacted = false, UpdatedAt = now });
            Assert.Null((await store.GetCheckInAsync(user.Id, item.Id))!.AttendedTogether);

            var undated = new CommunityEvent { Id = Guid.NewGuid(), Title = "Date pending", IsPublished = true };
            var startOnly = new CommunityEvent { Id = Guid.NewGuid(), Title = "End pending", StartsAt = now.AddDays(2), IsPublished = true };
            var pastStartOnly = new CommunityEvent { Id = Guid.NewGuid(), Title = "Already started", StartsAt = now.AddDays(-1), IsPublished = true };
            db.Events.AddRange(undated, startOnly, pastStartOnly);
            await db.SaveChangesAsync(); // Latest migration permits published events with partial/no times.
            var current = await store.ListEventsAsync(user.Id, false, now);
            Assert.Equal(3, current.Count);
            Assert.Equal(undated.Id, current.Last().Event.Id);
            Assert.Equal(pastStartOnly.Id, Assert.Single(await store.ListEventsAsync(user.Id, true, now)).Event.Id);
            await store.SetInterestAsync(user.Id, undated.Id, true, now);
            await store.SetInterestAsync(user.Id, undated.Id, true, now);
            await store.SetInterestAsync(user.Id, startOnly.Id, true, now);
            await store.SetInterestAsync(user.Id, pastStartOnly.Id, true, now);
            Assert.True(await store.HasInterestAsync(user.Id, undated.Id, true));
            Assert.True(await store.HasInterestAsync(user.Id, startOnly.Id, true));
            Assert.False(await store.HasInterestAsync(user.Id, pastStartOnly.Id, true));
            Assert.Single(await db.UsageEvents.Where(x => x.EventId == undated.Id && x.Action == "interest_joined").ToListAsync());

            // Final feedback uses atomic revisions, including the legacy partial response.
            item.StartsAt = now.AddHours(-3); item.EndsAt = now.AddHours(-1); await db.SaveChangesAsync();
            var feedbackWrites = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            {
                await using var competing = new KseMatchDbContext(options);
                return await new FeedbackService(new PostgresEventFlowStore(competing), TimeProvider.System).SaveAsync(user.Id, item.Id,
                    new(false, null, null, AttendanceOutcome.DidNotAttend, null, 1, "Private feedback", 0, Guid.NewGuid()));
            }));
            Assert.Single(feedbackWrites, r => r.Changed);
            Assert.Equal(7, feedbackWrites.Count(r => !r.Success));
            Assert.Single(await db.UsageEvents.Where(x => x.UserId == user.Id && x.Action == "feedback_submitted").ToListAsync());
            var final = (await store.GetCheckInAsync(user.Id, item.Id))!;
            Assert.Equal(1, final.FeedbackRevision);
            var feedbackService = new FeedbackService(store, TimeProvider.System);
            Assert.False((await feedbackService.SaveAsync(user.Id, item.Id,
                new(false, null, null, AttendanceOutcome.DidNotAttend, null, 1, "Private feedback", 0, final.LastFeedbackRequestId!.Value))).Changed);
            Assert.False(await store.SaveCheckInAsync(new() { UserId = user.Id, EventId = item.Id, Contacted = false, UpdatedAt = now }));

            var contactOnly = await store.GetOrCreateUserAsync("https://accounts.google.com", "contact-only-test", now);
            await store.RecordUsageAsync(contactOnly.Id, item.Id, "contact_attempt", now);
            Assert.Single(await store.PendingFeedbackAsync(contactOnly.Id, now));
            await store.SaveFeedbackPromptAsync(new() { UserId = contactOnly.Id, EventId = item.Id, SnoozedUntil = now.AddHours(24) });
            Assert.Empty(await store.PendingFeedbackAsync(contactOnly.Id, now));
            Assert.Single(await store.PendingFeedbackAsync(contactOnly.Id, now.AddHours(24)));
            Assert.True((await feedbackService.SaveAsync(contactOnly.Id, item.Id,
                new(false, null, null, AttendanceOutcome.AttendedAlone, null, null, null, 0, Guid.NewGuid()))).Success);
            Assert.False(await store.HasInterestAsync(contactOnly.Id, item.Id, false));
            await store.DeleteUserAsync(contactOnly.Id);
            Assert.Empty(await db.FeedbackPromptStates.ToListAsync());
            Assert.Null(await store.GetCheckInAsync(contactOnly.Id, item.Id));
            // This disposable account never sent external analytics; close its test cleanup request.
            await db.AnalyticsDeletionRequests.Where(x => x.UserId == contactOnly.Id).ExecuteDeleteAsync();

            using var rsa = RSA.Create(2048);
            var certificateRequest = new CertificateRequest("CN=Postgres test only", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = certificateRequest.CreateSelfSigned(now.AddDays(-1), now.AddDays(30));
            var factory = new PooledDbContextFactory<KseMatchDbContext>(options);
            ServiceProvider KeyProvider()
            {
                var services = new ServiceCollection(); services.AddLogging();
                services.AddDataProtection().SetApplicationName("KSEMatch:PostgresTests").ProtectKeysWithCertificate(cert)
                    .AddKeyManagementOptions(o => o.XmlRepository = new DatabaseKeyRepository(factory));
                return services.BuildServiceProvider();
            }
            string protectedValue;
            using (var first = KeyProvider()) protectedValue = first.GetRequiredService<IDataProtectionProvider>().CreateProtector("restart").Protect("still signed in");
            using (var restarted = KeyProvider()) Assert.Equal("still signed in", restarted.GetRequiredService<IDataProtectionProvider>().CreateProtector("restart").Unprotect(protectedValue));
            Assert.Contains("encryptedSecret", (await db.ProtectionKeys.AsNoTracking().SingleAsync()).Xml);

            await store.RecordUsageAsync(user.Id, item.Id, "event_opened", now);
            // Community writes run through the production PostgreSQL store too.
            var posts = new PostgresCommunityPostStore(db);
            var plan = new CommunityEvent { Id = Guid.NewGuid(), CreatorId = user.Id, Title = "Прогулянка Києвом — шукаю компанію", Description = "Зустріч біля кав’ярні. Ї, Є, І, Ґ 💙💛",
                Location = "Київ, Оболонська набережна", CreatedAt = now, UpdatedAt = now, IsPublished = true, Revision = 1 };
            Assert.True((await posts.SavePostAsync(plan, 0, new([1, 2, 3], "image/webp", 10, 10), false)).Saved);
            var ukrainian = (await store.GetEventAsync(plan.Id))!;
            Assert.Equal(plan.Title, ukrainian.Title); Assert.Equal(plan.Description, ukrainian.Description); Assert.Equal(plan.Location, ukrainian.Location);
            Assert.False((await posts.SavePostAsync(plan, 0, null, false)).Saved);
            Assert.NotNull(await posts.GetPosterAsync(plan.Id));
            Assert.False(await store.IsFeedbackParticipantAsync(user.Id, plan.Id));
            plan.Revision = 2; plan.Title = "Updated plan";
            var optedIn = await posts.SavePostAsync(plan, 1, null, false, creatorInterested: true);
            Assert.True(optedIn.Saved); Assert.True(optedIn.InterestChangedTo);
            Assert.True(await store.HasInterestAsync(user.Id, plan.Id, true));
            Assert.False((await posts.SavePostAsync(plan, 1, null, true, creatorInterested: false)).Saved);
            Assert.True(await store.HasInterestAsync(user.Id, plan.Id, true));
            Assert.Single(await db.UsageEvents.Where(x => x.EventId == plan.Id && x.Action == "interest_joined").ToListAsync());
            Assert.Equal("Updated plan", (await store.GetEventAsync(plan.Id))!.Title);
            Assert.NotNull(await posts.GetPosterAsync(plan.Id));
            plan.Revision = 3;
            Assert.True((await posts.SavePostAsync(plan, 2, null, true)).Saved);
            Assert.Null(await posts.GetPosterAsync(plan.Id));
            plan.Revision = 4;
            var unchanged = await posts.SavePostAsync(plan, 3, new([4, 5], "image/webp", 10, 10), false, creatorInterested: true);
            Assert.True(unchanged.Saved); Assert.Null(unchanged.InterestChangedTo);
            var peer = await store.GetOrCreateUserAsync("https://accounts.google.com", "post-participant", now);
            await store.SaveProfileAsync(peer.Id, new("Peer", "U112ABCDEF", true), now);
            await store.SetInterestNotificationEmailAsync(user.Id, "first@kse.org.ua");
            await store.SetInterestNotificationEmailAsync(peer.Id, "second@kse.org.ua");
            Task<Guid[]> EmailRecipients() => db.Database.SqlQuery<Guid>($"""
                SELECT "RecipientId" AS "Value" FROM ksematch."EventInterestEmails" WHERE "EventId" = {plan.Id}
                """).ToArrayAsync();
            Assert.Empty(await EmailRecipients());
            Assert.True(await store.SetInterestAsync(peer.Id, plan.Id, true, now));
            Assert.Equal(user.Id, Assert.Single(await EmailRecipients()));
            Assert.True(await store.SetInterestAsync(peer.Id, plan.Id, false, now));
            Assert.True(await store.SetInterestAsync(peer.Id, plan.Id, true, now));
            Assert.Equal(user.Id, Assert.Single(await EmailRecipients()));
            Assert.True(await posts.ActOnPostAsync(user.Id, plan.Id, Application.Models.PostAction.Finish, 4, now));
            Assert.False(await posts.ActOnPostAsync(user.Id, plan.Id, Application.Models.PostAction.Cancel, 4, now));
            Assert.Contains(await store.PendingFeedbackAsync(user.Id, now), e => e.Id == plan.Id);
            Assert.Contains(await store.PendingFeedbackAsync(peer.Id, now), e => e.Id == plan.Id);

            // Execute the actual reporting query on a controlled cohort: two explicitly
            // interested people, one response, and a sharing-only author excluded.
            var sharedOnly = new CommunityEvent { Id = Guid.NewGuid(), CreatorId = user.Id, Title = "Sharing only", Description = "Announcement",
                Location = "KSE", CreatedAt = now, UpdatedAt = now, IsPublished = true, Revision = 1 };
            Assert.True((await posts.SavePostAsync(sharedOnly, 0, null, false, creatorInterested: false)).Saved);
            Assert.True(await posts.ActOnPostAsync(user.Id, sharedOnly.Id, Application.Models.PostAction.Finish, 1, now));
            await store.RecordUsageAsync(peer.Id, plan.Id, "contact_attempt", now); // Does not double-count an existing interest.
            Assert.True((await feedbackService.SaveAsync(peer.Id, plan.Id,
                new(true, null, true, AttendanceOutcome.WithKseMatchCompany, 4, 5, null, 0, Guid.NewGuid()))).Success);
            var report = await File.ReadAllTextAsync(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../scripts/database/09-feedback-metrics.sql")));
            report = report.Split("-- Outcome distribution", StringSplitOptions.None)[0]
                .Replace("WHERE NOT u.\"IsDisabled\"", $"WHERE e.\"Id\" IN ('{plan.Id:D}', '{sharedOnly.Id:D}') AND NOT u.\"IsDisabled\"");
            await using (var reporting = new NpgsqlConnection(connection))
            {
                await reporting.OpenAsync();
                await using var query = new NpgsqlCommand(report, reporting);
                await using var rows = await query.ExecuteReaderAsync();
                Assert.True(await rows.ReadAsync());
                Assert.Equal(2L, rows.GetInt64(0)); Assert.Equal(1L, rows.GetInt64(1));
                Assert.Equal(50m, rows.GetDecimal(2)); Assert.Equal(1L, rows.GetInt64(3)); Assert.Equal(100m, rows.GetDecimal(4));
            }
            await posts.SetTourSeenAsync(user.Id); Assert.Equal(1, (await store.GetUserAsync(user.Id))!.TourVersion);
            var ownPlanId = plan.Id; plan.Id = item.Id;
            Assert.False((await posts.SavePostAsync(plan, 0, null, false)).Saved);
            await store.DeleteUserAsync(user.Id);
            Assert.Empty(await db.EventPosters.ToListAsync());
            Assert.Null(await store.GetEventAsync(ownPlanId));
            Assert.Empty(await db.Interests.AsNoTracking().ToListAsync());
            Assert.Empty(await db.CheckIns.AsNoTracking().ToListAsync());
            Assert.Empty(await db.UsageEvents.AsNoTracking().ToListAsync());
            Assert.Equal(user.Id, (await db.AnalyticsDeletionRequests.SingleAsync()).UserId);
            await store.DeleteUserAsync(user.Id); // Retry cannot duplicate the durable cleanup request.
            Assert.Single(await db.AnalyticsDeletionRequests.ToListAsync());
            Assert.Equal(4, await db.Events.CountAsync());
        }
        finally
        {
            // The name is generated above, never taken from configuration or an existing database.
            await using var drop = new NpgsqlCommand($"DROP DATABASE \"{databaseName}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
