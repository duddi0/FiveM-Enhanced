#if ACCOUNT_TESTS
using MySqlConnector;
using Core.Shared;

namespace Core.Server;

// Standalone test build only. Runtime login on stdin, fixture administrator via environment.
internal static class AccountTests
{
    public static async Task Main()
    {
        var runtime = Console.ReadLine() ?? throw new InvalidOperationException();
        var admin = Environment.GetEnvironmentVariable("CORE_TEST_ADMIN")
            ?? throw new InvalidOperationException("Provide CORE_TEST_ADMIN for fixture setup.");
        await using var db = new MySqlConnection(admin);
        await db.OpenAsync();
        if (!db.Database.EndsWith("_qa", StringComparison.Ordinal) ||
            new MySqlConnectionStringBuilder(runtime).Database != db.Database)
            throw new InvalidOperationException("Both connections must target the same isolated _qa schema.");
        var license = "test:" + Guid.NewGuid().ToString("N");
        async Task<object?> Sql(string query)
        {
            await using var cmd = new MySqlCommand(query, db);
            cmd.Parameters.AddWithValue("@license", license);
            return await cmd.ExecuteScalarAsync();
        }
        static void Assert(bool passed, string label)
        {
            if (!passed) throw new InvalidOperationException(label);
            Console.WriteLine("PASS " + label);
        }
        Task<string> Join(bool whitelist = false, string name = "O'Neil 🚗") =>
            Accounts.AdmitAsync(runtime, license, name, whitelist);

        const string account = "(SELECT id FROM accounts WHERE license=@license)";
        try
        {
            Assert(await Join() == "ok", "new account");
            Assert((string?)await Sql("SELECT display_name FROM accounts WHERE license=@license") == "O'Neil 🚗", "Unicode name");
            var id = await Sql("SELECT id FROM accounts WHERE license=@license");
            Assert(await Join(false, "Renamed") == "ok" && Equals(id, await Sql(
                "SELECT id FROM accounts WHERE license=@license AND display_name='Renamed'")), "reconnect retains ID");
            var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Join()));
            Assert(results.All(x => x == "ok") && Convert.ToInt64(await Sql(
                "SELECT COUNT(*) FROM accounts WHERE license=@license")) == 1, "concurrent upserts");
            Assert(await Join(true) == "Account awaiting whitelist approval.", "whitelist denial");
            await Sql("UPDATE accounts SET whitelisted=1 WHERE license=@license");
            Assert(await Join(true) == "ok", "whitelist approval");
            await Sql($"INSERT INTO bans(account_id,reason) VALUES ({account},'fixture')");
            Assert(await Join(true) == "Account banned.", "permanent ban overrides whitelist");
            await Sql($"UPDATE bans SET expires_at=NOW()+INTERVAL 1 HOUR WHERE account_id={account}");
            Assert(await Join() == "Account banned.", "active temporary ban");
            await Sql($"UPDATE bans SET expires_at=NOW()-INTERVAL 1 HOUR WHERE account_id={account}");
            Assert(await Join() == "ok", "expired ban");
            await Sql($"UPDATE bans SET expires_at=NULL,revoked_at=NOW() WHERE account_id={account}");
            Assert(await Join() == "ok", "revoked ban");
            var store = new LoginStore(runtime);
            var initial = await store.Read(license);
            var user = "test_" + Guid.NewGuid().ToString("N")[..12];
            var pass = Guid.NewGuid().ToString("N");
            Assert(!initial.Registered && initial.Name == null, "fresh license");
            Assert(!await store.Authenticate(initial,user,"short","short"), "short password rejected");
            Assert(!await store.Authenticate(initial,user,pass,""), "confirmation required");
            Assert(await store.Authenticate(initial,user,pass,pass), "register");
            Assert(!await store.Authenticate(initial,user,pass,pass), "no overwrite");
            var login = await store.Read(license);
            Assert(login.Registered && await store.Authenticate(login,user,pass,""), "password login");
            Assert(!await store.Authenticate(login with { Id = -1 },user,pass,""), "other license denied");
            Assert(!await store.Authenticate(login,"wrong",pass,""), "wrong username");
            for (int i=0;i<4;i++)
                Assert(!await store.Authenticate(login,user,pass+"x",""), "wrong password");
            Assert(!await store.Authenticate(login,user,pass,""), "lockout");
            await Sql($"UPDATE account_logins SET locked_until=UTC_TIMESTAMP()-INTERVAL 1 SECOND WHERE account_id={account}");
            Assert(await store.Authenticate(login,user,pass,""), "lockout expires");
            Assert(!await store.Create(login.Id,"A","Lee","2035-02-30","invalid"), "invalid character");
            Assert(await store.Create(login.Id,"Ada","Lee","1998-02-13","female"), "create character");
            Assert(!await store.Create(login.Id,"Ben","Lee","1999-01-01","male"), "second character rejected");
            var saved = await store.Read(license);
            Assert(saved.Name == "Ada Lee" && saved.Female, "automatic character load");
            var outfit = Core.Shared.CharacterData.Defaults(true);
            outfit[4]=12;
            float[] point=[195.5f,-933.3f,30.7f,144];
            Assert(await store.Save(saved.Id,outfit,null),"save appearance");
            Assert(await store.Save(saved.Id,null,point),"save position");
            var loaded = await store.Read(license);
            Assert(loaded.Female && loaded.Look!.SequenceEqual(outfit) && loaded.Position!.SequenceEqual(point),"appearance and position restored");
            outfit[0]=999;
            Assert(!await store.Save(saved.Id,outfit,null),"invalid heritage denied");
            Assert(!await store.Save(saved.Id,[1],null),"malformed look denied");
            Assert(!await store.Save(saved.Id,null,[0,0,0,0]),"origin rejected");
            Assert(!await store.Save(saved.Id,null,[1,2,float.NaN,0]),"nonfinite position rejected");
            Assert(!await store.Save(saved.Id,null,[1,2,5000,0]),"unsafe altitude rejected");
            Assert(!await store.Save(-1,null,point),"unknown account cannot save");
            Assert(Accounts.RoleAllows("mod","freeze") && !Accounts.RoleAllows("mod","ban")
                && !Accounts.RoleAllows("user","heal") && !Accounts.RoleAllows("admin","setrole"),"role restrictions");
            Assert(Accounts.CanSubmit(false,false,"signup") && !Accounts.CanSubmit(false,true,"signup"),"registration only on unused license");
            Assert(Accounts.CanSubmit(false,true,"login") && !Accounts.CanSubmit(false,false,"login"),"login only on registered license");
            Assert(!Accounts.CanSubmit(false,true,"create") && Accounts.CanSubmit(true,true,"create"),"creation requires authentication");
            var sessions = new Sessions();
            var entry = sessions.Reserve(license,"10")!;
            Assert(sessions.Reserve(license,"11")==null && !sessions.Bind(license,"10",4), "pending duplicate and early bind denied");
            entry.Admitted = true;
            Assert(!sessions.Bind(license,"11",4) && sessions.Bind(license,"10",4), "temporary ID binding");
            Assert(sessions.Connected(4)==entry && sessions.Find(4)==null && sessions.Online().Length==0,"pending login excluded from gameplay");
            entry.Account = saved;
            Assert(sessions.Find(4)==entry && sessions.Reserve(license,"12")==null, "online duplicate denied");
            sessions.Release(entry);
            var next = sessions.Reserve(license,"13")!;
            sessions.Release(entry);
            Assert(next != null && sessions.Reserve(license,"14")==null, "stale disconnect cannot release new session");
            next!.Deadline=DateTime.UtcNow.AddSeconds(-1);
            Assert(sessions.Reserve(license,"15")!=null,"abandoned login expires");
            Assert(!Accounts.Permitted(false,false,true) && !Accounts.Permitted(false,true,false)
                && Accounts.Permitted(true,false,false) && Accounts.Permitted(false,true,true), "permission gate");
            Assert(await Accounts.Moderate(runtime,null,"kick",saved.Id,"fixture"), "record kick");
            Assert(await Accounts.Moderate(runtime,null,"ban",saved.Id,"fixture") && await Join()=="Account banned.", "admin ban");
            Assert(await Accounts.Moderate(runtime,null,"unban",saved.Id,"fixture") && await Join()=="ok", "admin unban");
            Assert(!await Accounts.Moderate(runtime,null,"unban",saved.Id,"fixture"), "no duplicate unban");
            Assert(Convert.ToInt64(await Sql($"SELECT COUNT(*) FROM admin_actions WHERE target={account}"))==3,"audit log");
            Assert(await Accounts.Moderate(runtime,null,"setrole",saved.Id,"admin") && (await store.Read(license)).Role=="admin","persistent admin role");
            Assert(await Accounts.Moderate(runtime,null,"setrole",saved.Id,"user") && (await store.Read(license)).Role=="user","role revocation");
            foreach (var action in new[]{"warn","freeze","tp","tpm","bring","heal","revive","spectate","noclip"})
                Assert(Accounts.RoleAllows("admin",action) && await Accounts.Moderate(runtime,null,action,saved.Id,"fixture"), action+" permission and audit");
            Assert(!Accounts.RoleAllows("mod","tpm") && !Accounts.RoleAllows("user","tpm"),"waypoint restricted to admins");
            Assert(Core.Shared.CharacterData.DryGround(35,null) && Core.Shared.CharacterData.DryGround(12,0)
                && !Core.Shared.CharacterData.DryGround(-3,0) && !Core.Shared.CharacterData.DryGround(float.NaN,null),"waypoint land and water checks");
            var place=Core.Shared.Place.All[0];
            var task=new Core.Shared.TimedAction();
            Assert(!task.Start(place,default,0),"out of zone denied");
            Assert(task.Start(place,place.Point,0) && !task.Start(place,place.Point,1),"single action");
            task.Cancel();
            Assert(task.Poll(place.Point,4000)==null,"cancelled");
            Assert(task.Start(place,place.Point,5000) && task.Poll(null,5100)==null && task.Current==null,"zone exit cancels");
            Assert(task.Start(place,place.Point,6000) && task.Poll(place.Point,6500)==null &&
                task.Poll(place.Point,9500)==place && task.Poll(place.Point,9600)==null,"complete once");
            Assert(await Needs.Change(runtime,saved.Id,0,0)==new Needs(100,100),"initial needs");
            Assert(await Needs.Change(runtime,saved.Id,-1,-2)==new Needs(99,98),"online decay");
            Assert(await Needs.Change(runtime,saved.Id,-200,-200)==new Needs(0,0),"needs bounded");
            Assert(await Needs.Change(runtime,saved.Id,35,45)==new Needs(35,45),"meal persisted");
            var game=new Gameplay(runtime);
            Assert(HudMetrics.Speed(25)==90 && HudMetrics.Speed(0)==0,"HUD speed conversion");
            Assert(HudMetrics.Altitude(0.8f,0)==null && HudMetrics.Altitude(4.2f,0)==4
                && HudMetrics.Altitude(0.8f,15)==1 && HudMetrics.Altitude(0.8f,16)==1
                && HudMetrics.Altitude(float.NaN,15)==null,"HUD altitude visibility");
            Assert(HudMetrics.Percent(float.NaN)==0 && HudMetrics.Percent(120)==100,"HUD clamping");
            Assert(HudMetrics.Stamina(0)==100 && HudMetrics.Stamina(65)==35 && HudMetrics.Stamina(100)==0,"stamina inversion");
            Assert(HudMetrics.Parachute(false,-1,-1,false)=="None" && HudMetrics.Parachute(false,0,-1,true)=="Ready"
                && HudMetrics.Parachute(true,0,-1,true)=="Freefall" && HudMetrics.Parachute(false,2,-1,true)=="Open"
                && HudMetrics.Parachute(false,3,0,true)=="Landing","parachute state mapping");
            Assert(HudMetrics.Stress(95,20,false,0,1)==100 && HudMetrics.Stress(0,0,false,0,1)==0,"stress bounds");
            Assert(HudMetrics.Harness(100,100,true)==85 && HudMetrics.Harness(100,100,false)==100,"belt wear");
            Assert(HudMetrics.HasBelt(0) && !HudMetrics.HasBelt(8) && !HudMetrics.HasBelt(13),"belt availability");
            Assert(HudMetrics.ValidChannel(0) && HudMetrics.ValidChannel(99) && !HudMetrics.ValidChannel(100),"radio limits");
            var notifications = new System.Collections.Concurrent.ConcurrentDictionary<long, long>();
            Gameplay.Committed += (key, profile) => notifications[key]=profile.Bank;
            var wallet=await game.Money(saved.Id,Guid.NewGuid(),"deposit",1000,0);
            Assert(wallet.Cash==4000 && wallet.Bank==26000,"deposit in cents");
            async Task<bool> Accepted(Func<Task<Profile>> change)
            {
                try{await change();return true;}catch(Refused){return false;}
            }
            var req=Guid.NewGuid();
            var repeated=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Accepted(()=>game.Money(saved.Id,req,"withdraw",1000,0))));
            Assert(repeated.Count(x=>x)==1,"retry processed exactly once");
            Assert(!await Accepted(()=>game.Money(saved.Id,Guid.NewGuid(),"withdraw",9999999,0)),"overdraft denied");
            await Sql("INSERT INTO accounts(license,display_name) VALUES(CONCAT(@license,'b'),'Peer')");
            const string peerQuery="(SELECT id FROM accounts WHERE license=CONCAT(@license,'b'))";
            var peer=Convert.ToInt64(await Sql("SELECT "+peerQuery));
            await Sql($"INSERT INTO characters(account_id,slot,first_name,last_name,dob,appearance) VALUES({peerQuery},1,'Peer','Test','2000-01-01','{{}}')");
            try
            {
                var sent=await Task.WhenAll(Enumerable.Range(0,3).Select(_=>Accepted(()=>game.Money(saved.Id,Guid.NewGuid(),"transfer",11000,peer))));
                Assert(sent.Count(x=>x)==2 && (await game.Read(peer)).Bank==47000 && (await game.Read(saved.Id)).Bank==3000,"concurrent transfers conserve funds");
                Assert(notifications[saved.Id]==3000 && notifications[peer]==47000,"wallet notifications to both players");
                Assert((await game.History(saved.Id)).Length==4,"ledger matches committed transactions");
                var watch=System.Diagnostics.Stopwatch.StartNew();
                var batch=Enumerable.Range(0,32).Select(i=>i%2==0
                    ? game.Money(saved.Id,Guid.NewGuid(),"transfer",1,peer)
                    : game.Money(peer,Guid.NewGuid(),"transfer",1,saved.Id));
                await Task.WhenAll(batch);
                Assert((await game.Read(saved.Id)).Bank==3000 && (await game.Read(peer)).Bank==47000,
                    $"32 opposing transfers conserved balances in {watch.ElapsedMilliseconds} ms");
                await game.World(saved.Id,Guid.NewGuid(),"contact",peer,"Peer");
                await game.World(saved.Id,Guid.NewGuid(),"text",peer,"Hello");
                Assert((await game.Read(peer)).Messages.Single().EndsWith("Hello"),"message delivered");
                await game.Change(peer,Guid.NewGuid(),"fixture",0,(p,_)=>p.Bank+=150000);
                await game.World(peer,Guid.NewGuid(),"buy",0);
                await game.World(peer,Guid.NewGuid(),"grant",saved.Id);
                Assert((await new Gameplay(runtime).Read(peer)).Allows(peer,saved.Id),"key persists");
                await game.Inventory(saved.Id,Guid.NewGuid(),"shop","buy:water");
                await game.Cabinet(saved.Id,peer,Guid.NewGuid(),true,1);
                Assert((await game.Read(peer)).Cabinet.Count==1,"shared apartment storage");
                await game.Change(saved.Id,Guid.NewGuid(),"fixture",0,(p,_)=>p.Cash+=200);
                await game.World(peer,Guid.NewGuid(),"revoke",saved.Id);
                Assert(!(await game.Read(peer)).Allows(peer,saved.Id) && !await Accepted(()=>game.Cabinet(saved.Id,peer,Guid.NewGuid(),false,1)),"revocation enforced");
                var time=DateTime.UtcNow;
                Assert(!await Accepted(()=>game.Case(saved.Id,peer,"ems","fine","test",time)),"EMS cannot fine");
                await game.Case(saved.Id,peer,"police","fine","test",time);
                Assert((await game.Read(peer)).Bank==44500,"fine debited");
                await game.Case(saved.Id,peer,"police","custody","test",time);
                await game.Case(saved.Id,peer,"ems","treat","test",time);
                var patient=await game.Read(peer);
                Assert(patient.Custody>time && patient.Records.Count==3,"custody and medical record persisted");
            }
            finally
            {
                await Sql($"DELETE FROM characters WHERE account_id={peerQuery}");
                await Sql("DELETE FROM accounts WHERE license=CONCAT(@license,'b')");
            }
            var order=Guid.NewGuid();
            var purchase=await game.Inventory(saved.Id,order,"shop","buy:water");
            Assert(purchase.Cash==4800 && purchase.Bag[1].Serial==order,"payment and item delivery");
            Assert(!await Accepted(()=>game.Inventory(saved.Id,order,"shop","buy:water")),"no duplicated purchase");
            Assert((await game.Inventory(saved.Id,Guid.NewGuid(),"stash","store:1")).Stash[1].Serial==order,"stash metadata");
            await game.Inventory(saved.Id,Guid.NewGuid(),"stash","take:1");
            Assert((await game.Inventory(saved.Id,Guid.NewGuid(),"bag","use:1")).Bag.Count==0 &&
                (await Needs.Change(runtime,saved.Id,0,0)).Thirst==80,"consume water once");
            await game.Change(saved.Id,Guid.NewGuid(),"fixture",0,(p,_)=>{
                for(var i=0;i<12;i++) p.Add(new Item("bread",Guid.NewGuid(),saved.Id));
            });
            Assert(!await Accepted(()=>game.Inventory(saved.Id,Guid.NewGuid(),"shop","buy:meal")) && (await game.Read(saved.Id)).Cash==4800,"full bag rolls back price");
            var dropped=await game.Put(saved.Id,Guid.NewGuid(),1,place.Point);
            var serial=dropped.Drop!.Item.Serial;
            Assert((await game.Nearby(place.Point)).Any(x=>x.Owner==saved.Id),"nearby ground drop");
            Assert(!await Accepted(()=>game.Pickup(saved.Id,Guid.NewGuid(),saved.Id,default,serial)),"remote pickup denied");
            await game.Pickup(saved.Id,Guid.NewGuid(),saved.Id,place.Point,serial);
            Assert(!await Accepted(()=>game.Pickup(saved.Id,Guid.NewGuid(),saved.Id,place.Point,serial)),"duplicate pickup denied");
            Assert(!await Accepted(()=>game.BuyCar(saved.Id,Guid.NewGuid(),"blista")),"insufficient purchase rejected");
            await game.Change(saved.Id,Guid.NewGuid(),"fixture",0,(p,_)=>p.Bank=200000);
            var vin=Guid.NewGuid();
            await game.BuyCar(saved.Id,vin,"blista");
            Assert((await game.Read(saved.Id)).Vehicle!.Vin==vin,"ownership survives reload");
            var vehicle=(await game.Read(saved.Id)).Vehicle!;
            vehicle.Transition("retrieve",false);
            vehicle.Transition("activate",true);
            try { vehicle.Transition("retrieve",true);Assert(false,"duplicate vehicle"); }
            catch(Refused){Assert(true,"duplicate retrieval denied");}
            vehicle.Transition("store",true);
            vehicle.Transition("retrieve",false);
            vehicle.Transition("recover",false);
            Assert(vehicle.State=="stored","interrupted retrieval recovery");
            var now=DateTime.UtcNow;
            await game.Shift(saved.Id,Guid.NewGuid(),"work","delivery",false,now);
            Assert(!await Accepted(()=>game.Shift(saved.Id,Guid.NewGuid(),"delivery","finish",false,now)),"early completion denied");
            var earned=await game.Shift(saved.Id,Guid.NewGuid(),"delivery","finish",false,now.AddMinutes(1));
            Assert(earned.Paycheck==4950 && !earned.Duty,"delivery award");
            Assert(!await Accepted(()=>game.Shift(saved.Id,Guid.NewGuid(),"delivery","finish",false,now.AddMinutes(2))),"duplicate job rejected");
            var paid=await game.Shift(saved.Id,Guid.NewGuid(),"work","collect",false,now.AddMinutes(2));
            Assert(paid.Paycheck==0 && paid.Bank==earned.Bank+4950,"collect once");
            Assert(!await Accepted(()=>game.Shift(saved.Id,Guid.NewGuid(),"work","collect",false,now.AddMinutes(2))),"wage replay denied");
            foreach (var route in new[]{"taxi","truck","mechanic"})
            {
                now=now.AddHours(2);
                await game.Change(saved.Id,Guid.NewGuid(),"fixture",0,(p,_)=>{
                    p.Bag.Clear();p.Add(new Item("kit",Guid.NewGuid(),saved.Id));
                });
                await game.Shift(saved.Id,Guid.NewGuid(),"work",route,false,now);
                Assert(!await Accepted(()=>game.Shift(saved.Id,Guid.NewGuid(),route,"finish",false,now.AddMinutes(3))),route+" checks vehicle");
                Assert(!(await game.Shift(saved.Id,Guid.NewGuid(),route,"finish",true,now.AddMinutes(3))).Duty,route+" completion");
            }
            Assert(!await Accepted(()=>game.Inventory(saved.Id,Guid.NewGuid(),"shop","buy:loot")),"loot unavailable in shop");
            if(db.Database.EndsWith("_qa",StringComparison.Ordinal))
            {
                await Sql("UPDATE robbery_sites SET available_at=UTC_TIMESTAMP() WHERE site='shop'");
                await game.Change(saved.Id,Guid.NewGuid(),"fixture",0,(p,_)=>{
                    p.Bag.Clear();
                    p.Add(new Item("kit",Guid.NewGuid(),saved.Id));
                    p.Add(new Item("kit",Guid.NewGuid(),saved.Id));
                });
                await game.Crime(saved.Id,Guid.NewGuid(),"craft",false);
                await game.Crime(saved.Id,Guid.NewGuid(),"craft",false);
                Assert(!await Accepted(()=>game.Crime(saved.Id,Guid.NewGuid(),"robbery",false)),"police required");
                var raid=await game.Crime(saved.Id,Guid.NewGuid(),"robbery",true);
                Assert(raid.Records.Last().Contains("evidence"),"robbery evidence");
                Assert(!await Accepted(()=>game.Crime(saved.Id,Guid.NewGuid(),"robbery",true)),"shared cooldown");
                Assert((await game.Crime(saved.Id,Guid.NewGuid(),"sell",false)).Cash==raid.Cash+20000,"trade payout");
                Assert(!await Accepted(()=>game.Crime(saved.Id,Guid.NewGuid(),"sell",false)),"no replay of loot");
            }
            await using var restricted = new MySqlConnection(runtime);
            await restricted.OpenAsync();
            try
            {
                await new MySqlCommand("UPDATE accounts SET whitelisted=1 WHERE 1=0", restricted).ExecuteNonQueryAsync();
                throw new InvalidOperationException("runtime can grant whitelist");
            }
            catch (MySqlException ex) when (ex.Number is 1142 or 1143)
            {
                Console.WriteLine("PASS runtime cannot grant whitelist");
            }
        }
        finally
        {
            await Sql($"DELETE FROM staff_roles WHERE account_id={account}");
            await Sql($"DELETE FROM admin_actions WHERE target={account}");
            await Sql($"DELETE FROM characters WHERE account_id={account}");
            await Sql($"DELETE FROM account_logins WHERE account_id={account}");
            await Sql($"DELETE FROM bans WHERE account_id={account}");
            await Sql("DELETE FROM accounts WHERE license=@license");
        }
    }
}
#endif

















