using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Path = System.IO.Path;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Image;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Models.Eft.Quests;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Services.Commerce;

namespace Quartermaster;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.helveticxheros.quartermaster";
    public string Name { get; init; } = "Quartermaster";
    public string Author { get; init; } = "HeLveTiCxHeRoS";
    public List<string>? Contributors
    {
        get; init;
    }
    public SemanticVersioning.Version Version { get; init; } = new("0.3.4");
    public SemanticVersioning.Range SptVersion { get; init; } = new("5.0.1");
    public bool HasPrepatcher
    {
        get; init;
    }
    public List<string>? Incompatibilities
    {
        get; init;
    }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies
    {
        get; init;
    }
    public string? Url { get; init; } = "https://github.com/HeLveTiCxHeRoS/Quartermaster-SPT";
    public string License { get; init; } = "MIT";
}

// Stable fictional game-template identifiers; they are neither secrets nor encrypted code.
internal static class Ids
{
    public static readonly MongoId Trader = new("78a100000000000000000001");
    public static readonly MongoId Quest = new("78a100000000000000000002");
    public static readonly MongoId Documents = new("78a100000000000000000003");
    public static readonly MongoId InventoryList = new("78a100000000000000000004");
    public static readonly MongoId DepotCard = new("78a100000000000000000005");
    public static readonly MongoId Prapor = new("54cb50c76803fa8b248b4571");
    public static readonly MongoId Rubles = new("5449016a4bdc2d6f028b456f");
    public static readonly MongoId DocumentDonor = new("675f7acc4076a741a3061566");
    public const string SpawnId = "QuartermasterDocuments_Warehouse6_2F";
    public const string WelcomeEn = "Prapor told me about you. I normally do not work with strangers, but apparently you can deliver. I have supplies you may not find from the other traders. Welcome to the business. We will see what you are worth.";
    // SHA-256 derives repeatable 24-character offer IDs from item keys to avoid duplicate offers.
    public static MongoId Deterministic(string key) => new(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("quartermaster:" + key))).ToLowerInvariant()[..24]);
}

[Injectable(TypePriority = OnLoadOrder.TraderRegistration + 100)]
public sealed class Register(
    TradersTable traders,
    TemplateTable templates,
    LocaleTable locales,
    LocationTable locations,
    CustomItemService items,
    CustomQuestService quests,
    ModHelper modHelper,
    JsonUtil json,
    ImageRouterService images,
    TraderConfig traderConfig,
    RagfairConfig ragfair,
    MailSendService mail,
    ISptLogger<Register> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var dir = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        if (traders.ContainsKey(Ids.Trader) || templates.Quests.ContainsKey(Ids.Quest) ||
            templates.Items.ContainsKey(Ids.Documents) ||
            templates.Items.ContainsKey(Ids.InventoryList) ||
            templates.Items.ContainsKey(Ids.DepotCard))
        {
            throw new InvalidOperationException("Quartermaster IDs already present; remove duplicate mod.");
        }

        var original = traders[Ids.Prapor].Base!;
        var info = original with
        {
            Id = Ids.Trader,
            Name = "Quartermaster",
            Nickname = "Quartermaster",
            Surname = "",
            Location = "Industrial district",
            Avatar = "/files/trader/avatar/quartermaster.png",
            UnlockedByDefault = false,
            BalanceRub = 0,
            BalanceDollar = 0,
            BalanceEuro = 0,
            Discount = 0,
            BuyerUp = false,
            Insurance = original.Insurance! with
            {
                Availability = false
            },
            Repair = original.Repair! with
            {
                Availability = false
            },
            LoyaltyLevels = [original.LoyaltyLevels![0] with
                {
                    MinLevel = 0,
                    MinSalesSum = 0,
                    MinStanding = 0,
                    BuyPriceCoefficient = 100
            }],
            ItemsBuy = new ItemBuyData
            {
                Category = [],
                IdList = []
            },
            ItemsBuyProhibited = new ItemBuyData
            {
                Category = [],
                IdList = []
            },
            IsCanTransferItems = false,
            IsCanTransferItemsFromPve = false
        };
        traders[Ids.Trader] = new Trader
        {
            Base = info,
            Assort = new TraderAssort
            {
                Items = [],
                BarterScheme = [],
                LoyalLevelItems = []
            },
            QuestAssort = new()
            {
                ["started"] = [],
                ["success"] = [],
                ["fail"] = []
            },
            Dialogue = []
        };
        traderConfig.UpdateTime.Add(new UpdateTime
        {
            Name = "Quartermaster",
            TraderId = Ids.Trader,
            Seconds = new()
            {
                Min = 3600,
                Max = 3600
            }
        });
        ragfair.Traders[Ids.Trader] = false;
        images.AddRoute("/files/trader/avatar/quartermaster", Path.Combine(dir, "quartermaster.png"));
        // SPT 5 locales are lazy-loaded. Register transformations, not modifications of transient dictionaries.
        foreach (var locale in locales.Global)
        {
            var lang = locale.Key;
            locale.Value.AddTransformer(d =>
                {
                    if (d == null)
                    {
                        return d;
                    }

                    d[Ids.Trader + " FullName"] = "Quartermaster";
                    d[Ids.Trader + " FirstName"] = "Quartermaster";
                    d[Ids.Trader + " Nickname"] = "Quartermaster";
                    d[Ids.Trader + " Location"] = lang == "ge" ? "Industriegebiet" : "Industrial district";
                    d[Ids.Trader + " Description"] = lang == "ge" ? Ids.WelcomeEn : "A former military logistician. Welcome to the business.";
                    return d;
                });
        }
        // Clone a native game quest-document asset, not a new bundle.
        var donor = templates.Items[Ids.DocumentDonor];
        var documentResult = items.CreateItem(
            new NewItemDetails
            {
                NewItem = donor with
                {
                    Id = Ids.Documents,
                    Name = "quartermaster_shipping_documents",
                    Properties = donor.Properties! with
                    {
                        QuestItem = true,
                        CanSellOnRagfair = false,
                        ExaminedByDefault = true,
                        QuestConditions = null
                    }
                },
                AddToHandbook = false,
                AddToFleaPriceDb = false,
                AddToWeaponShelf = false,
                Locales = new()
                {
                    ["ge"] = new()
                    {
                        Name = "Verlorene Lieferdokumente",
                        ShortName = "Lieferdokumente",
                        Description = "Lieferunterlagen von Quartermaster."
                    },
                    ["en"] = new()
                    {
                        Name = "Lost shipping documents",
                        ShortName = "Shipping documents",
                        Description = "Quartermaster's lost delivery records."
                    }
                }
            },
            Assembly.GetExecutingAssembly());
        if (!documentResult.Success || !templates.Items.ContainsKey(Ids.Documents) ||
            templates.Items.ContainsKey(Ids.InventoryList) ||
            templates.Items.ContainsKey(Ids.DepotCard))
        {
            throw new InvalidOperationException("Quartermaster document registration failed: " + string.Join("; ", documentResult.Errors ?? []));
        }
        // Two distinct native visual assets, both quest-only, never tradable.
        RegisterFactoryItem(
            Ids.InventoryList,
            new("619268ad78f4fa33f173dbe5"),
            "quartermaster_inventory_list",
            "Versiegelte Inventarliste",
            "Inventarliste",
            "Versiegelte Lagerbestandsliste von Quartermaster.",
            "Sealed inventory list",
            "Inventory list",
            "Quartermaster's sealed inventory records.");
        RegisterFactoryItem(
            Ids.DepotCard,
            new("67bdf097600629c8f20322e5"),
            "quartermaster_depot_card",
            "Depot-Zugangskarte",
            "Zugangskarte",
            "Zugangskarte zu Quartermasters Depot.",
            "Depot access card",
            "Access card",
            "Access card for Quartermaster's depot.");
        void RegisterFactoryItem(
            MongoId id,
            MongoId donorId,
            string internalName,
            string deName,
            string deShort,
            string deDesc,
            string enName,
            string enShort,
            string enDesc)
        {
            var originalItem = templates.Items[donorId];
            var result = items.CreateItem(
                new NewItemDetails
                {
                    NewItem = originalItem with
                    {
                        Id = id,
                        Name = internalName,
                        Properties = originalItem.Properties! with
                        {
                            QuestItem = true,
                            CanSellOnRagfair = false,
                            ExaminedByDefault = true,
                            QuestConditions = null
                        }
                    },
                    AddToHandbook = false,
                    AddToFleaPriceDb = false,
                    AddToWeaponShelf = false,
                    Locales = new()
                    {
                        ["ge"] = new()
                        {
                            Name = deName,
                            ShortName = deShort,
                            Description = deDesc
                        },
                        ["en"] = new()
                        {
                            Name = enName,
                            ShortName = enShort,
                            Description = enDesc
                        }
                    }
                },
                Assembly.GetExecutingAssembly());
            if (!result.Success || !templates.Items.ContainsKey(id))
            {
                throw new InvalidOperationException("Quartermaster Factory item registration failed: " + string.Join("; ", result.Errors ?? []));
            }
        }
        var quest = json.DeserializeFromFile<Quest>(Path.Combine(dir, "quest.json"));
        var texts = json.DeserializeFromFile<Dictionary<string, Dictionary<string, string>>>(Path.Combine(dir, "quest-locales.json"));
        var questResult = quests.CreateQuest(new NewQuestDetails
        {
            NewQuest = quest ?? throw new InvalidDataException("quest.json missing"),
            Locales = texts ?? throw new InvalidDataException("quest locales missing")
        });
        if (!questResult.Success || !templates.Quests.ContainsKey(Ids.Quest))
        {
            throw new InvalidOperationException("Quartermaster quest registration failed: " + string.Join("; ", questResult.Errors ?? []));
        }

        var loot = locations.Bigmap!.LooseLoot!.Value ?? throw new InvalidOperationException("Customs loot missing");
        var donorPoint = loot.Spawnpoints!.First(x => x.Template?.Id == "Barter_Info_Project (7) [cbcd3262-470f-4c97-8383-17708ee53d8e]");
        var reloads = !ReferenceEquals(loot, locations.Bigmap!.LooseLoot!.Value);
        logger.Info($"Quartermaster: Customs loose loot uses fresh data on access: {reloads}.", null);
        var position = json.DeserializeFromFile<DocumentPosition>(Path.Combine(dir, "document-position.json"))
        ?? throw new InvalidDataException("Missing document-position.json");
        var factoryDay = locations.Factory4Day!.LooseLoot!.Value ?? throw new InvalidOperationException("Factory day loot missing");
        var factoryNight = locations.Factory4Night!.LooseLoot!.Value ?? throw new InvalidOperationException("Factory night loot missing");
        var factoryAnchorId = "Barter_Info_Project (1) [b41d39ee-305b-4605-a11b-f52c0f7f9a3c]";
        var anchors = new Dictionary<string, SpawnpointTemplate>(StringComparer.OrdinalIgnoreCase)
        {
            ["factory4_day"] = factoryDay.Spawnpoints!.First(x => x.Template?.Id == factoryAnchorId).Template!,
            ["factory4_night"] = factoryNight.Spawnpoints!.First(x => x.Template?.Id == factoryAnchorId).Template!
        };
        var factory = json.DeserializeFromFile<FactoryPositions>(Path.Combine(dir, "factory-positions.json"))
        ?? throw new InvalidDataException("Missing factory-positions.json");
        RaidDocuments.Install(donorPoint.Template!, position, anchors, factory, logger);
        WelcomeMail.Install(mail, logger);
        logger.Info("Quartermaster: trader, Prapor quest, Warehouse 6 second-floor document spawn registered.", null);
        return Task.CompletedTask;
    }
}

[Injectable(TypePriority = OnLoadOrder.PresetCallbacks + 100)]
public sealed class Catalogue(
    TradersTable traders,
    TemplateTable templates,
    ItemHelper itemHelper,
    PresetHelper presets,
    ISptLogger<Catalogue> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var data = traders[Ids.Trader].Assort!;
        int skipped = 0;
        int added = 0;
        foreach (var (tpl, item) in templates.Items.OrderBy(x => x.Key.ToString()).ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.Type != "Item" || item.Properties is not { QuestItem: false, Width: > 0, Height: > 0 } p ||
                string.IsNullOrWhiteSpace(p.Prefab?.Path) ||
                (tpl == Ids.Documents || tpl == Ids.InventoryList || tpl == Ids.DepotCard) ||
                !itemHelper.IsValidItem(item, null))
            {
                continue;
            }

            try
            {
                var rootId = Ids.Deterministic("offer:" + tpl);
                if (data.BarterScheme.ContainsKey(rootId))
                {
                    continue;
                }

                var root = new Item
                {
                    Id = rootId,
                    Template = tpl,
                    ParentId = "hideout",
                    SlotId = "hideout",
                    Upd = new Upd
                    {
                        StackObjectsCount = 999999,
                        OriginalStackObjectsCount = 999999,
                        UnlimitedCount = true
                    }
                };
                List<Item> offer = [root];
                if (presets.HasPreset(tpl) && presets.GetDefaultPreset(tpl) is { Items.Count: > 0 } preset)
                {
                    var pRoot = preset.Items.FirstOrDefault(x => x.Template == tpl && !preset.Items.Any(y => y.Id.ToString() == x.ParentId));
                    if (pRoot != null)
                    {
                        var keys = preset.Items.ToDictionary(x => x.Id.ToString(), x => x.Id == pRoot.Id ? rootId : Ids.Deterministic(tpl + ":" + x.Id));
                        offer = preset.Items.Select(x => x.Id == pRoot.Id
                            ? x with
                            {
                                Id = rootId,
                                ParentId = "hideout",
                                SlotId = "hideout",
                                Upd = (x.Upd ?? new Upd()) with
                                {
                                    StackObjectsCount = 999999,
                                    OriginalStackObjectsCount = 999999,
                                    UnlimitedCount = true
                                }
                            }
                            : x with
                            {
                                Id = keys[x.Id.ToString()],
                                ParentId = x.ParentId != null && keys.TryGetValue(x.ParentId, out var parent) ? parent.ToString() : x.ParentId
                            }).ToList();
                    }
                }
                if (offer.Count == 1)
                {
                    itemHelper.AddUpdObjectToItem(root, tpl.ToString());
                    root.Upd!.StackObjectsCount = 999999;
                    root.Upd.UnlimitedCount = true;
                }
                data.Items.AddRange(offer);
                data.BarterScheme[rootId] = [[new BarterScheme
                        {
                            Template = Ids.Rubles,
                            Count = 1
                }]];
                data.LoyalLevelItems[rootId] = 1;
                added++;
            }
            catch (Exception e)
            {
                skipped++;
                logger.Warning("Quartermaster item skipped: " + tpl + " " + e.Message, null);
            }
        }
        var roots = data.Items.Where(i => i.ParentId == "hideout" && i.SlotId == "hideout").ToArray();
        if (roots.Length != data.BarterScheme.Count ||
            data.Items.Select(i => i.Id).Distinct().Count() != data.Items.Count ||
            roots.Any(i => i.Template == Ids.Documents || i.Template == Ids.InventoryList || i.Template == Ids.DepotCard ||
                !data.LoyalLevelItems.ContainsKey(i.Id)) ||
            data.BarterScheme.Values.Any(b => b.Count != 1 || b[0].Count != 1 || b[0][0].Template != Ids.Rubles || b[0][0].Count != 1))
        {
            throw new InvalidOperationException("Quartermaster catalogue integrity check failed");
        }

        logger.Info(
            $"Quartermaster: {data.BarterScheme.Count} virtual one-ruble offers ({added} newly added), {skipped} exceptions.",
            null);
        return Task.CompletedTask;
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 10000)]
public sealed class LateCatalogue(Catalogue catalogue) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken token) => catalogue.OnLoadAsync(token);
}

// Sends one local in-game welcome message after successful quest completion.
internal static class WelcomeMail
{
    private static MailSendService? service;
    private static ISptLogger<Register>? log;
    public static void Install(MailSendService mail, ISptLogger<Register> logger)
    {
        service = mail;
        log = logger;
        var target = AccessTools.DeclaredMethod(
            typeof(QuestController),
            nameof(QuestController.CompleteQuest),
            [typeof(PmcData), typeof(CompleteQuestRequestData), typeof(MongoId)])
        ?? throw new MissingMethodException("CompleteQuest");
        new Harmony("local.quartermaster.welcome").Patch(
            target,
            prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(WelcomeMail), nameof(Before))),
            postfix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(WelcomeMail), nameof(After))));
    }
    // Harmony requires positional argument names (__0, __1) and a preserved __state.
    private static void Before(PmcData __0, CompleteQuestRequestData __1, out bool __state)
    {
        __state = __1.QuestId == Ids.Quest &&
        __0.Quests?.Any(q => q.QId == Ids.Quest && q.Status != QuestStatusEnum.Success) == true;
    }
    private static void After(PmcData __0, MongoId __2, bool __state)
    {
        if (!__state ||
            __0.Quests?.Any(q => q.QId == Ids.Quest && q.Status == QuestStatusEnum.Success) != true)
        {
            return;
        }

        try
        {
            service?.SendDirectNpcMessageToPlayer(__2, Ids.Trader.ToString(), MessageType.NpcTraderMessage,
                Ids.WelcomeEn, null, null, null, null);
        }
        catch (Exception e)
        {
            log?.Warning("Quartermaster greeting not sent: " + e.Message, null);
        }
    }
}

public sealed record DocumentPosition(float X, float Y, float Z);
public sealed record FactoryPositions(DocumentPosition InventoryList, DocumentPosition DepotCard);
// Inserts quest-only items into generated raid loot and checks that each appears once.
internal static class RaidDocuments
{
    private sealed record QuestSpawn(MongoId Item, SpawnpointTemplate Anchor, DocumentPosition Position, string Name, string Guid);
    private static readonly Dictionary<string, QuestSpawn[]> byMap = new(StringComparer.OrdinalIgnoreCase);
    private static ISptLogger<Register>? log;
    public static void Install(
        SpawnpointTemplate source,
        DocumentPosition configured,
        Dictionary<string, SpawnpointTemplate> factoryAnchors,
        FactoryPositions factory,
        ISptLogger<Register> logger)
    {
        if (!float.IsFinite(configured.X) || !float.IsFinite(configured.Y) || !float.IsFinite(configured.Z) ||
            configured.X < 556 ||
            configured.X > 584 ||
            configured.Y < 5.7f ||
            configured.Y > 12 ||
            configured.Z < -92 ||
            configured.Z > -46)
        {
            throw new InvalidDataException("Document location must be inside Warehouse 6 upper floor bounds.");
        }

        foreach (var p in new[]
            {
                factory.InventoryList,
                factory.DepotCard
        })
        {
            if (p == null || !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z) ||
                p.X < 10 ||
                p.X > 30 ||
                p.Y < 0 ||
                p.Y > 12 ||
                p.Z < 30 ||
                p.Z > 50)
            {
                throw new InvalidDataException("Factory quest position outside configured office area.");
            }
        }

        byMap["bigmap"] = [new(Ids.Documents, source, configured, Ids.SpawnId, "78a10000-0000-4000-8000-000000000003")];
        foreach (var (map, anchor) in factoryAnchors)
        {
            byMap[map] =
            [
                new(
                    Ids.InventoryList,
                    anchor,
                    factory.InventoryList,
                    "QuartermasterFactoryInventoryList",
                    "78a10000-0000-4000-8000-000000000004"),
                new(Ids.DepotCard,anchor,factory.DepotCard,"QuartermasterFactoryDepotCard","78a10000-0000-4000-8000-000000000005")
            ];
        }

        log = logger;
        var h = new Harmony("local.quartermaster.raid-document");
        var native = AccessTools.DeclaredMethod(typeof(LocationLootGenerator), "GenerateDynamicLoot")
        ?? throw new MissingMethodException("GenerateDynamicLoot");
        var final = AccessTools.DeclaredMethod(typeof(LocationLootGenerator), nameof(LocationLootGenerator.GenerateLocationLoot))
        ?? throw new MissingMethodException("GenerateLocationLoot");
        h.Patch(
            native,
            prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(RaidDocuments), nameof(AddForcedPoint))) { priority = Priority.Last });
        h.Patch(
            final,
            postfix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(RaidDocuments), nameof(AuditOrRestore))) { priority = Priority.Last });
    }
    private static SpawnpointTemplate Point(QuestSpawn spawn)
    {
        var docId = new MongoId();
        var at = spawn.Position;
        return spawn.Anchor with
        {
            Id = spawn.Name + " [" + spawn.Guid + "]",
            Root = docId.ToString(),
            IsAlwaysSpawn = false,
            Position = new Vector3
            {
                X = at.X,
                Y = at.Y,
                Z = at.Z
            },
            Items = [new SptLootItem
                {
                    Id = docId,
                    Template = spawn.Item,
                    Upd = new Upd { StackObjectsCount = 1 }
            }]
        };
    }
    // Harmony positional arguments: generated loose loot (__0) and game map identifier (__2).
    private static void AddForcedPoint(LooseLoot __0, string __2)
    {
        if (!byMap.TryGetValue(__2, out var spawns))
        {
            return;
        }

        var list = (__0.SpawnpointsForced ?? []).Where(x => !(x.Template?.Items?.Any(i => spawns.Any(s => s.Item == i.Template)) ?? false)).ToList();
        foreach (var spawn in spawns)
        {
            list.Add(new Spawnpoint
            {
                LocationId = spawn.Name,
                Probability = 1,
                Template = Point(spawn)
            });
        }

        __0.SpawnpointsForced = list;
    }
    // The Harmony postfix receives the map argument and the resulting loot list.
    private static void AuditOrRestore(string __0, List<SpawnpointTemplate> __result)
    {
        if (!byMap.TryGetValue(__0, out var spawns))
        {
            return;
        }

        foreach (var spawn in spawns)
        {
            var points = __result.Where(x => x.Items?.Any(i => i.Template == spawn.Item) == true).ToList();
            if (points.Count == 0)
            {
                // The returned raid loot is authoritative.
                __result.Add(Point(spawn));
                points = __result.Where(x => x.Items?.Any(i => i.Template == spawn.Item) == true).ToList();
            }
            if (points.Count != 1)
            {
                throw new InvalidOperationException("Quartermaster: duplicate quest item spawn " + spawn.Name);
            }

            var p = points[0].Position!;
            log?.Info($"Quartermaster raid output: {__0} {spawn.Name} at ({p.X}, {p.Y}, {p.Z}).", null);
        }
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 10001)]
public sealed class ServerSelfTest(
    LocationLootGenerator generator,
    SPTarkov.Server.Core.Services.Locales.LocaleService localeService,
    ISptLogger<ServerSelfTest> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken token)
    {
        // Only the isolated dev test runtime has this marker; never auto-run in a player's normal server.
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, ".quartermaster-selftest")))
        {
            return Task.CompletedTask;
        }

        foreach (var lang in new[]
            {
                "ge",
                "en"
        })
        {
            for (int i = 0; i < 2; i++)
            {
                var d = localeService.GetLocaleDb(lang);
                foreach (var name in new[]
                    {
                        "FullName",
                        "FirstName",
                        "Nickname"
                })
                {
                    if (!d.TryGetValue(Ids.Trader + " " + name, out var value) || value != "Quartermaster")
                    {
                        throw new InvalidOperationException("Quartermaster locale missing: " + lang + " " + name);
                    }
                }
            }
        }
        logger.Info("Quartermaster self-test: trader name survives repeated German and English locale reads.", null);
        TestAccessPolicy.SelfTest();
        logger.Info("Quartermaster TestAccessPolicy self-test passed: enable, disable, completed quest, unrelated trader preserved.", null);
        for (int i = 0; i < 2; i++)
        {
            var generated = generator.GenerateLocationLoot("bigmap");
            var docs = generated.Where(x => x.Items?.Any(z => z.Template == Ids.Documents) == true).ToArray();
            if (docs.Length != 1 || docs[0].Items!.Count(x => x.Template == Ids.Documents) != 1)
            {
                throw new InvalidOperationException("Quartermaster forced raid test failed");
            }
        }
        logger.Info("Quartermaster self-test: two generated Customs raids each contain exactly one quest document.", null);
        foreach (var map in new[]
            {
                "factory4_day",
                "factory4_night"
        })
        {
            for (int i = 0; i < 2; i++)
            {
                var generated = generator.GenerateLocationLoot(map);
                foreach (var expected in new[]
                    {
                        (Ids.InventoryList, 18.53f, 8.64f, 40.77f),
                        (Ids.DepotCard, 17.54f, 2.37f, 41.44f)
                })
                {
                    var points = generated.Where(x => x.Items?.Any(z => z.Template == expected.Item1) == true).ToArray();
                    if (points.Length != 1 || points[0].Items!.Count(x => x.Template == expected.Item1) != 1)
                    {
                        throw new InvalidOperationException("Quartermaster Factory spawn missing or duplicated");
                    }

                    var point = points[0].Position!;
                    if (Math.Abs(point.X - expected.Item2) > 0.001f || Math.Abs(point.Y - expected.Item3) > 0.001f ||
                        Math.Abs(point.Z - expected.Item4) > 0.001f)
                    {
                        throw new InvalidOperationException("Quartermaster Factory coordinate mismatch");
                    }
                }
                if (generated.Any(x => x.Items?.Any(z => z.Template == Ids.Documents) == true))
                {
                    throw new InvalidOperationException("Customs document leaked into Factory");
                }
            }
            logger.Info($"Quartermaster self-test: two {map} raids contain both Factory quest items at exact coordinates.", null);
        }
        return Task.CompletedTask;
    }
}

public sealed record TestAccessRequest : SPTarkov.Server.Core.Models.Utils.IRequestData
{
    [System.Text.Json.Serialization.JsonPropertyName("profileId")]
    public string? ProfileId
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonPropertyName("enabled")]
    public bool? Enabled
    {
        get; init;
    }
}
public sealed record TestAccessResult(
    [property: System.Text.Json.Serialization.JsonPropertyName("ok")] bool Ok,
    [property: System.Text.Json.Serialization.JsonPropertyName("profileId")] string ProfileId,
    [property: System.Text.Json.Serialization.JsonPropertyName("testEnabled")] bool TestEnabled,
    [property: System.Text.Json.Serialization.JsonPropertyName("unlocked")] bool Unlocked,
    [property: System.Text.Json.Serialization.JsonPropertyName("questCompleted")] bool QuestCompleted,
    [property: System.Text.Json.Serialization.JsonPropertyName("error")] string? Error = null);

// Applies temporary trader access without changing the quest or unrelated trader state.
internal static class TestAccessPolicy
{
    public static TestAccessResult Apply(PmcData profile, bool? enabled)
    {
        var id = profile.Id?.ToString() ?? "";
        if (profile.TradersInfo == null || !profile.TradersInfo.TryGetValue(Ids.Trader, out var state))
        {
            return new(
                false,
                id,
                false,
                false,
                false,
                "Quartermaster is not initialized in this profile. Return to main menu and reload profile.");
        }

        var complete = profile.Quests?.Any(q => q.QId == Ids.Quest && q.Status == QuestStatusEnum.Success) == true;
        if (enabled.HasValue)
        {
            state.Unlocked = complete || enabled.Value;
        }

        var unlocked = state.Unlocked == true;
        return new(true, id, unlocked && !complete, unlocked, complete);
    }
    public static void SelfTest()
    {
        var p = new PmcData
        {
            Id = new MongoId("78a1000000000000000000a0"),
            TradersInfo = new()
            {
                [Ids.Trader] = new TraderInfo
                {
                    Unlocked = false,
                    LoyaltyLevel = 1,
                    Standing = 0,
                    SalesSum = 0
                },
                [Ids.Prapor] = new TraderInfo
                {
                    Unlocked = true,
                    LoyaltyLevel = 2,
                    Standing = 0.5,
                    SalesSum = 500
                }
            },
            Quests = [new QuestStatus
                {
                    QId = Ids.Quest,
                    Status = QuestStatusEnum.Started,
                    StartTime = 0,
                    StatusTimers = [],
                    CompletedConditions = ["existing-condition"]
            }]
        };
        var start = p.Quests![0];
        var originalPrapor = p.TradersInfo![Ids.Prapor];
        if (Apply(p, null).Unlocked || !Apply(p, true).TestEnabled || !Apply(p, null).Unlocked ||
            Apply(p, false).Unlocked ||
            p.Quests[0].Status != QuestStatusEnum.Started ||
            p.Quests[0].CompletedConditions?.Single() != "existing-condition" ||
            p.TradersInfo[Ids.Prapor] != originalPrapor)
        {
            throw new InvalidOperationException("F12 reversible access test failed");
        }

        start.Status = QuestStatusEnum.Success;
        if (!Apply(p, false).Unlocked || Apply(p, true).TestEnabled ||
            p.Quests[0].Status != QuestStatusEnum.Success)
        {
            throw new InvalidOperationException("F12 completed quest preservation failed");
        }

        var missing = new PmcData
        {
            Id = new MongoId("78a1000000000000000000a1"),
            TradersInfo = []
        };
        if (Apply(missing, true).Ok || missing.TradersInfo!.Count != 0)
        {
            throw new InvalidOperationException("F12 missing trader guard failed");
        }
    }
}

[Injectable]
public sealed class TestAccessService(
    SPTarkov.Server.Core.Helpers.Profile.ProfileHelper profiles,
    SPTarkov.Server.Core.Servers.SaveServer save,
    ISptLogger<TestAccessService> logger)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public async ValueTask<string> Handle(TestAccessRequest request, MongoId sessionId, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (string.IsNullOrEmpty(request.ProfileId) || !save.ProfileExists(sessionId))
            {
                return Json(new(false, "", false, false, false, "No active SPT profile."));
            }

            var profile = profiles.GetPmcProfile(sessionId);
            if (profile?.Id?.ToString() != request.ProfileId)
            {
                return Json(new(false, "", false, false, false, "Active PMC profile mismatch."));
            }

            var previous = profile.TradersInfo?.GetValueOrDefault(Ids.Trader)?.Unlocked;
            var result = TestAccessPolicy.Apply(profile, request.Enabled);
            if (result.Ok && request.Enabled.HasValue && previous != result.Unlocked)
            {
                try
                {
                    await save.SaveProfileAsync(sessionId, token);
                }
                catch (Exception e)
                {
                    profile.TradersInfo![Ids.Trader].Unlocked = previous;
                    logger.Warning("Quartermaster F12 access save failed: " + e.Message, null);
                    return Json(new(false, request.ProfileId, false, previous == true, result.QuestCompleted, "Save failed; no change applied."));
                }
                logger.Info(
                    $"Quartermaster F12 test access: enabled={result.TestEnabled}, unlocked={result.Unlocked}, quest completed={result.QuestCompleted}.",
                    null);
            }
            return Json(result);
        }
        finally
        {
            gate.Release();
        }
    }
    private static string Json(TestAccessResult value) => System.Text.Json.JsonSerializer.Serialize(value);
}

[Injectable]
public sealed class TestAccessRouter(JsonUtil json, TestAccessService service) : StaticRouter(
    json,
    [new RouteAction<TestAccessRequest>(
            "/quartermaster/test-access",
            async (url,request,sessionId,output,token)=>await service.Handle(request,sessionId,token))])
{
}
