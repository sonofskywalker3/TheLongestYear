# What's New in The Longest Year

What changed in each release, newest first. Every small change, and everything before 1.0.27, is in the [full changelog](CHANGELOG.md).

## 1.2.78

**Fixed: some bundles had no picture, or the wrong one.** The extra bundles from the Hard and Extreme Bundles per room settings had a blank space where their picture should be, and many other bundles on TLY Custom boards showed a different bundle's picture. Now every bundle has its own, using the game's art. Boards you've already started get their pictures when you load your save, and nothing you've donated changes. Thanks to Zivse for asking about it.

## 1.2.77

**Fixed: bundles could ask for crops nobody can grow, with Cornucopia - More Crops and Stardew Valley Expanded together.** With both installed, Cornucopia stops selling its own Cucumber, Butternut Squash and Sweet Potato seeds and its Pear, Persimmon and Nectarine saplings, because Stardew Valley Expanded has its own. Bundles could still ask for the Cornucopia ones. Now they only ask for the ones you can get. If your board already asks for one, it's swapped for something else when you load your save. Anything you've donated stays. This only happened with mod items allowed in bundles, which is off by default.

**Fixed: the health and energy bars could cover the JP counter.** In a small window, or once your bars had grown, they reached up over it. The counter now moves to the left of them.

## 1.2.76

**Changed: the first load is quicker with more supported mods together.** The first time you load a save after adding a mod or updating this one, The Longest Year spends a few seconds working out when each item can be reached. The answers for 12 more pairs of supported mods now come with the mod, so it skips that step for them: Cornucopia - More Flowers with Stardew Valley Expanded, East Scarp, Ridgeside Village, Sunberry Village, Visit Mount Vapius or Archaeology Skill; Archaeology Skill with Cornucopia - More Crops, East Scarp or Ridgeside Village; and Visit Mount Vapius with Stardew Valley Expanded, East Scarp or Ridgeside Village. Your bundles don't change.

## 1.2.75

**Fixed: a Lava Eel ask could turn into another fish.** If a bundle asked for Lava Eel, the ask was swapped for a different fish the next time you opened the save. You can catch Lava Eel in the mines (floors 80 to 119), so the ask now stays. An ask that was already swapped keeps its new fish.

**New: Cornucopia - More Flowers is supported.** Bundles and weekly goals can now ask for its flowers, sized and timed for when you can really get them. Its rare seeds at Pierre's count as year 2 seeds, so Pierre's Special Order opens those too. It works alongside Cornucopia - More Crops. I checked it with version 1.5.7.

## 1.2.74

**Fixed: bundles could ask for some modded saplings weeks before you could buy them.** Orchard bundles treated every sapling as sold from day 1. A sapling is now asked for only once a shop you can reach sells it. This changes Breadfruit, Dragon Fruit and Lychee from Cornucopia - More Crops, and Void Citrus from Visit Mount Vapius. Saplings no shop sells are left out.

**Changed: bundles never ask for a modded item the mod can't work out a date for.** Base game bundles are the same as before.

## 1.2.73

**New: keep hearts with villagers.** The JP shop's Carryover tab now has a row for each villager you've reached a heart with. Buy hearts one at a time, up to the most you've had with them, and you start every loop at that many. The first heart costs 30 JP, the second 60, the third 90 and so on, before your Upgrade prices setting. Villagers you can date stop at 8 hearts, everyone else at 10. Dating and marriage still start over. Villagers from other mods work too. Hearts from loops before this update don't count, only the ones you have when you load your save and any you reach after. Thanks to mjlol73 for asking.

**Fixed: a new farm could get stuck on the first weekly screen.** On the hardest settings, week 1 could have no theme to offer. The weekly screen opened with no cards and couldn't be closed. Now that week starts without a theme and tells you so, and later weeks are normal.

**Fixed: focus cards could come a week late.** After a rewind into a week like that, you didn't get your focus cards until week 2. They now come up on day 1.

**Fixed: the weekly screen didn't fit in a small window.** It now uses a smaller layout when the window is too short for the full one.

## 1.2.72

**New: set your own prices.** Make a file called `prices.json` in `Mods/TheLongestYear` with only the prices you want to change, for example `{ "keep_coop": 300, "reroll": 25 }`, and restart the game. `prices-reference.txt` in the same folder lists every id with its normal price: every upgrade, the shrine boosts, the weekly re-roll and each banish. An upgrade price you set is its Normal price, so the Upgrade prices setting still raises or lowers it.

**Fixed: Residual Charm didn't stop slimes from hurting you.** It stopped them sliming you, but their hits still did damage. Now it works like the Slime Charmer Ring.

**Fixed: the settings page said every change applies straight away.** Starting gold waits for your next loop and Gil's Trophies gear slots for your next board, and the page now says so.

**Fixed: two settings labels ran under their controls in a small window.** "Bundles per room (TLY Custom only)" is now "Bundles per room", and "Allow mod items in custom bundles" is now "Mod items in custom bundles".

## 1.2.71

**Fixed: Night Fishing asked for daytime fish.** Sea Cucumber and Octopus can be caught at the Night Market's submarine, but at the beach they are daytime fish. Night Fishing no longer asks for either. Bundles you already have stay as they are until your next loop. Thanks to Tintenklexs.

**Fixed: some scenes about dating or marriage didn't start over with the loop.** If you dated or married someone, scenes that depend on it could stay marked as seen in the next loop. With Defense Division installed, that moved its story ahead. Those scenes now start over with your relationships. Thanks to mjlol73.

## 1.2.70

**If you've already been looping a lot after a win, please read this.** Year 2 will start from a copy of your farm, made when you win. If you won before this update and looped again, your next win makes that copy. If you've already looped many times, you may still want to start a new farm before moving to year 2, or you may find it too easy. I'm trying to balance it for an average year 1 completion, not one with tons of extra JP and upgrades going in.

**New: your winning year is kept for Year 2.** When you win, the mod copies your save before you spend any JP or choose between Loop again and Keep playing. Nothing you do afterwards changes that copy. If you already won and chose Keep playing, the copy is made the next time you load that farm. The copies are in TheLongestYear/ClearSaves, beside your Saves folder. Please leave them there.

**New: After the Win.** Win, choose Loop again, and the JP shop gets a new tab with 14 upgrades that would be far too strong for a normal run. You won, now go crazy. Each one you own can be switched on or off on the Active tab of the Junimo shrine. None of these 14 carry into Year 2.

- **Double JP** (2,000 JP): All Junimo Point gains are increased by 100%. Adds to Junimo Favor.
- **Half Price** (2,000 JP): Everything in the JP shop costs half as much.
- **Keep All Hearts** (2,500 JP): Villagers keep their friendship with you every loop. Up to 10 hearts, or 8 for anyone you can date.
- **Keep Your Gold** (2,000 JP): Start each loop with the gold you had at the end of the last one.
- **Keep Every Recipe** (1,500 JP): Every cooking and crafting recipe you know stays known.
- **Keep Your Backpack** (1,500 JP): Everything you are carrying comes with you, tools and backpack size included. Quest items stay behind.
- **Double Output** (2,000 JP): Machines and tappers have a 50% chance to make double.
- **Overnight Machines** (2,500 JP): Machines and tappers are ready the next morning, casks included. Not incubators.
- **Evergreen** (3,000 JP): Crops and fruit trees grow in any season on your farm. If you switch this off, crops that are out of season die overnight.
- **Giant's Harvest** (2,500 JP): Every crop you harvest gives double, giant crops included.
- **Tireless** (1,500 JP): Nothing you do uses energy.
- **Untouchable** (2,000 JP): Nothing can hurt you.
- **Lucky Every Day** (750 JP): Every day is as lucky as a day can be.
- **Fleet Foot** (1,000 JP): You run 50% faster.

**New: Junimo Stash IV and V.** The stash now goes up to 20 slots for 2,100 JP and 24 slots for 2,975 JP. Thanks to mjlol73.

**New: three more mods are supported.** Yet Another Cooking Skill (Cooking Skill Redux), Apex Mastery and Visit Mount Vapius. The Longest Year knows what each one adds and when it can first be had in a year.

**Changed: supported mods work better together.** Some mods add extra items, shop stock or forage only when another mod is installed too. Those extras now count for Cornucopia More Crops with Stardew Valley Expanded, Sunberry Village or Visit Mount Vapius, for Visit Mount Vapius with Archaeology Skill or Sunberry Village, and for Archaeology Skill with Yet Another Cooking Skill.

**Fixed: the last slot of Junimo Stash III was drawn over your backpack.** The 16th slot sat below the chest, on top of your own items. The stash is now always drawn in full rows.

## 1.2.69

**New: shoulder buttons switch tabs at the Junimo shrine.** On the shrine on your farm, LB and RB on a controller move between the tabs. Thanks to mjlol73.

**Changed: weekly goals are clearer with a screen reader.** When a goal asks for fewer than usual this week, the spoken text now says so, like "16 Dandelion, normally 22". Before, it read the two numbers one after the other. Each goal is now its own sentence, on the weekly screen and in the Bundle Log, and the weekly quest says it the same way. Thanks to mongalongwen.

**Fixed: bundles could ask for Cloth too early.** Cloth was dated from week 4 because a Recycling Machine sometimes turns a Soggy Newspaper into one. A machine result that depends on luck no longer counts as a way to get an item. Cloth is now asked for from week 9, or week 6 with Cornucopia. Cork Bobber and Tent Kit, which need Cloth, are asked for from week 9.

## 1.2.68

**New: Archaeology Skill is supported.** The Longest Year now knows Archaeology Skill's items, machines and recipes, and when each can first be had in a year. A recipe the skill teaches counts from the week you could reach that Archaeology level, the same as a base-game skill. With the mod installed a Battery Pack can be asked for from week 3, because its Grinder turns a Dwarf Gadget into one. The skill already had its Keep rows at the Junimo shrine.

**Fixed: the Bundle Log's items could not be reached with a controller.** The cursor stopped only on whole rows, so an item's name never showed without the mouse. It now stops on each item a bundle still needs. Left and right move along the row. Thanks to mjlol73.

**Fixed: the Allow mod items in custom bundles setting said other mods aren't supported.** With it on, bundles ask only for items from the supported mods. Items from any other mod are still left out. Thanks to Celjhyn.

## 1.2.65

**New: shrine keeps for books other mods add.** Every book another mod adds now has a Keep row at the Junimo shrine, 500 JP each. A kept book is already read when the next loop starts. The price is high on purpose until I know what each book does. If a mod's books deserve a different price, tell me which ones. Thanks to mjlol73.

**New: a Pinned tab at the Junimo shrine.** Every upgrade you have pinned is listed in one place, and you can buy it from there. Thanks to Nijah.

**New: Undo all at the rewind shrine.** What you buy at the rewind shrine now takes effect when you close it. Until then, Undo all takes back everything bought this visit and returns the JP. Thanks to Nijah.

**New: Residual ring powers.** Owned a ring in an earlier loop? The Junimo shrine now sells its effect for the rest of the loop, from 150 to 400 JP. Each one you buy raises the price of the others. 19 rings have one, and the rows tell you which ring unlocks each. Wearing the real ring alongside adds nothing.

**New: the weekly screen helps you plan.** Each theme card lists Easier and Harder items: things the bundles still need that you can find this week, which its bonus makes easier to get or its drawback makes harder. Under the cards are all the items to look for this week. Things you can buy are left off. Hover any icon for the bundles it is for. A Bundle Log button opens the full log. Hovering a goal on a card now names its bundle too, and the Bundle Log marks this week's goals with a yellow "!". Thanks to Celjhyn.

**Changed: the two weekly cards no longer ask for mostly the same things.** When two themes share half or more of their goals, another theme is offered in its place. When no other theme has goals, the week shows one card.

**Changed: the first week of a new farm asks one goal a card.** Only the first week of the first loop. Every week after is as before.

**Fixed: Simple Skills Extended 2, Apex Mastery and Vanilla Plus Professions kept their progress through the rewind.** Their levels, masteries and talents now start over with the loop. Vanilla Plus Professions gets one talent point for each skill level you keep. Thanks to mjlol73.

**Fixed: the Shrine of Challenge stayed on after a rewind.** A loop that switched it on left the mines hard in the next one.

**Fixed: Sunberry Village's Lunar Bean could be asked for in Fall.** Its seed is only traded for a Moonberry, which you can't count on, so Lunar Bean and what is made from it are no longer goals.

**Fixed: emptied coal carts in the mines stayed empty after a rewind.** The mine floors now start fresh each loop.

## 1.2.64

**New: shrine keeps for skills other mods add.** Every skill a SpaceCore mod adds (Cooking, Archaeology and the like) now has its own Keep Level 1–10 chain at the Junimo shrine, priced and unlocked like the vanilla skill keeps. A kept skill starts each loop at its level with its recipes, and you pick its professions again. Thanks to mjlol73.

## 1.2.63

**New: Ridgeside Village is supported.** The Longest Year now knows Ridgeside Village's items, shops, fish, forage and maps, and when each can first be reached in a year. The village and the Hike Trail are open from week 1. The Ridge Forest, Ridge Falls, the Summit and the Ridge Pond count from year 2, and so do the goods only found there. It also knows how Ridgeside sits beside Stardew Valley Expanded, East Scarp and Sunberry Village.

**New: Ridgeside's loan and the rewind.** The rewind takes back a Ridgeside loan, the money and the balance both. While a loan is unpaid, the shrine keeps that cost money (tools, buildings, the bus, the backpack and the like) are locked, so a loan can't buy what you carry into the next loop. The first time you take a loan in a loop, the Junimos have a word with you the next morning.

**New: Keep Rivera's Secret (150 JP).** Carry Rivera's Secret from Ridgeside Village through the rewind: Ridgeside fish sell for twice as much, every loop. It is only shown with Ridgeside Village installed.

**Changed: Ridgeside's story starts over each loop.** The Ridge Falls bridge, the way into the Summit, Jio's shop and the two order boards go back to how a new game has them, and the log on the way to the Ridge Forest comes back.

**Changed: Random Cart Days gives exactly two cart days a week.** Before, each day rolled on its own, so a week could have one cart day or four. Now it is always two, on different days each week, and never on a festival.

**Changed: Ridgeside's Traveling Cart.** Ridgeside's Wednesday cart on the Hike Trail counts as a cart day, and a visit there counts toward the Red Cabbage Seeds the game promises from the cart in year 1. With Random Cart Days on, Ridgeside players get three cart days a week, each in the Forest or on the Hike Trail. With Cart Catalog, the planning shrine shows where the cart is today.

**Fixed: things made from a late mod item were asked for at the wrong time.** When a mod item can only be had from a set week, what you make from it now waits for that week too. Before, the board could ask for those goods too early, or not know when to ask for them at all.

**Fixed: loading a save in Fall or Winter was slower.** Some oaks and maples change their look for Fall and Winter. The mod took them for new trees, worked out every item route again on each load, and could count Mossy Seed as available from week 1. It now knows they are the same trees.

## 1.2.62

**New: a hotkey for the Bundle Log.** Press P, or L3 on a controller, to open the Bundle Log from anywhere. Press it again to close it. You can change the keys or turn the hotkey off in the mod's settings. Thanks to mjlol73.

## 1.2.61

**Fixed: Custom Community Center Bundles changed TLY's bundles.** With Custom Community Center Bundles (or Challenging Community Center Bundles) installed, that mod swapped its own versions of some bundles into the Community Center every morning, so on a TLY Custom board the Center asked for things the Bundle Log did not, like the same four Spring Crops on every farm. The Longest Year now keeps its own board in place on TLY Custom boards. On a vanilla-type board the other mod still works as before. Thanks to mjlol73.

## 1.2.60

**Changed: Cornucopia More Crops 1.7.0 is supported.** The yellow "checked against 1.6.3" warning is gone with Cornucopia 1.7.0, and a Cornucopia save loads as fast as a vanilla one again. If you are still on Cornucopia 1.6.3, update it: with the older version the warning comes back and some of its trees can be asked for at the wrong time. Thanks to Celjhyn and mjlol73.

**Changed: Cornucopia's new trees.** In Cornucopia 1.7.0, Bamboo and the cinnamon, camphor, eucalyptus and melaleuca trees grow from a seed you plant, and nothing gets asked for before a planted tree could have grown. Cinnamon Sticks can be asked for from week 4 and Bamboo from week 10. Camphor, eucalyptus and melaleuca leaves only fall now and then when you shake the tree, so they are no longer asked for. Olives now grow on a tree and can be asked for from Fall.

## 1.2.59

**Fixed: mine monsters stayed tougher in every loop after one reached the bottom of the mines.** Reaching floor 120 makes the game's mine monsters tougher, with more health and harder hits. The rewind sent the mines back but kept that, so every later loop's mines stayed at the tougher level. Each loop now starts with normal mine monsters until you reach the bottom again, and a farm that was already rewound is fixed the next time you load it. Thanks to StevanieA.

**Changed: the Bundle Log book is gone.** The Bundle Log is a side tab on the Collections page, which you can open from anywhere, so the book only took up an inventory slot. Copies you already have are put away on their own, and the Junimos' opening tour now points you to your collections instead.

**Changed: week 1 goals ask for less.** In the first week of each loop, a goal no longer asks for more than about a quarter of what you could gather of that item in a full week. Before, one first-week goal could ask for 15 Perch. Later weeks are unchanged. Thanks to Celjhyn.

## 1.2.55

**Fixed: placing a focus-card building with a controller.** Robin's placement screen opened with no way to reach the Build button, so the building had to be placed with the mouse. It now opens on Build. Thanks to Celjhyn.

**Fixed: the controller stopped working after the mouse moved.** With the Junimo shrine open, moving the mouse left the controller unable to move until the menu was reopened. Switching back to the controller now works straight away in both shrines, the books, notices and the loop recap. Thanks to Celjhyn.

## 1.2.53

**Fixed: a farm missing from the load screen after a last-day proposal.** On versions before 0.19.117, proposing on the last day of a loop could leave the villager stuck as your partner after the rewind: they floated in a dark corner of the farmhouse, a red error showed each morning, and the farm could vanish from the load screen. Those farms show up and load again, and the villager goes back home.

## 1.2.52

**New: screen reader support with Stardew Access.** With Stardew Access installed, The Longest Year's own menus are read aloud: the weekly theme picker, the focus card picks, the rewind scenes, the loop recap, the Junimo upgrade shop, the planning shrine, the Bundle Log, the books and the banish picker. Move with the usual movement keys and choose with Stardew Access's left click key. The Bundle Log tab on the Collections page and the JP counter on screen are not read yet.

**Fixed: the middle focus card could not be reached with the d-pad.** With controller-style menus on, one press moved two cards. It now moves one.

**Fixed: the planning shrine with a controller-style cursor.** A click on the selected row now buys the boost or focus card. Before, the click had to land on the Buy button.

## 1.2.48

**New: Bog's Monster Mash is supported.** The Longest Year now knows what Bog's Monster Mash's monsters drop, and counts those drops as a way to get an item. Mushrooms, Salmonberries and Frozen Tears can be asked for from week 1, Chanterelles from week 2, and Moss from week 3 instead of week 6. Its very rare drops, like Stardrop Tea and the Metal Head weapons, are never asked for. Thanks to Celjhyn.

**Fixed: mushroom goals too easy with Bog's Monster Mash.** Asks were sized from foraging alone, while Dust Spirits hand out Common Mushrooms on most kills. Asks now count what monsters drop, so Common Mushroom, Morel and Chanterelle asks are larger with the mod installed. Thanks to Celjhyn.

## 1.2.47

**New: Alchemistry is supported.** The Longest Year now knows Alchemistry's items, machines, potions and Mage's Rest, and when each can first be reached in a year. Mage's Rest opens a few days into each loop, once the Wizard's letter arrives. Machines and dishes taught by letter count from the letter's skill level or friendship, and dishes that only the Apothecary Cauldron makes count from when you can build the cauldron. It also knows how Alchemistry sits beside Stardew Valley Expanded. Thanks to Celjhyn.

**Fixed: base-game fish asked for in large numbers with Alchemistry.** The board didn't know Alchemistry adds its own fish to the same waters, so it expected more of the usual fish from each cast than you really get. Those asks are now smaller, for example Smallmouth Bass in Spring. Thanks to Celjhyn.

**Fixed: a fish pond that asks for something the fish itself lists was never counted.** With Sunberry Village, the Barkfish and Bonbon Fish ponds now count, so Moss and Cranberry Candy can be asked for from week 5.

## 1.2.46

**New: Sword and Sorcery is supported.** The Longest Year now knows Sword and Sorcery's items, shops, crops and maps, and when each can first be reached. Most of the mod sits behind its later chapters, so it waits for year 2. The Coastal Guild counts from week 10 and the Underforge from week 13. Thanks to Celjhyn.

**New: Keep Coastal Guild (350 JP).** Start each loop with the Coastal Guild built in East Scarp. While you own it, Mateo doesn't hand out the guild's building order again. It is only shown with Sword and Sorcery installed.

**Changed: Sword and Sorcery's offhand weapon goes back each loop.** Keep Worn Gear keeps your boots, rings, trinket and Sword and Sorcery armor. It no longer keeps a second weapon in the offhand slot, the same as the weapon you hold.

**Fixed: Sword and Sorcery's special orders didn't rewind.** Orders you had taken stayed taken, and once the Coastal Guild was built, a later loop could never get its building order again. Taken and finished Sword and Sorcery orders now go back with the loop, and the guild's order board starts fresh.

**Fixed: the Deep Dark elevator remembered your deepest floor.** Sword and Sorcery's dungeon floors now reset with the loop.

## 1.2.45

**New: Sunberry Village is supported.** The Longest Year now knows Sunberry Village's items, shops, fish, crops, animals and maps, and when each can first be reached in a year. Its mines open in stages, two weeks apart: the top levels in week 1, down to the deepest levels and the Bottom in week 9. Sunberry Farm counts from year 2, and the Twilight Festival stalls count only on the festival day. It also knows how Sunberry Village sits beside Stardew Valley Expanded and East Scarp. The rewind takes the village's progress (the Golden Sunberry, the shortcut to the Bottom, the Moonberry stall) back to a fresh game. Thanks to Celjhyn.

**Fixed: Midnight Carp asked for in week 1 and in Summer with Sunberry Village.** Sunberry Village lists the carp with no season deep in its mines. A fish found only on a map that opens late now counts from that map's week, in the seasons left by then, so the carp is back to Fall and Winter. Thanks to Celjhyn.

**Fixed: modded boss fish could be asked for more than once.** A fish a mod lets you catch only once (Stardew Valley Expanded's Turretfish and Wolf Snapper, the Seven Deadly Sins boss fish, Sunberry Village's Aberrant and Angler Jr.) is now asked for one at a time and is never a shrine donation goal, the same as the base game's legendary fish.

## 1.2.43

**New: East Scarp is supported.** The Longest Year now knows East Scarp's items, shops, fish, crops, animals and maps, and when each can first be reached in a year. Its festival stalls count only on their festival days. It also knows how East Scarp sits beside Stardew Valley Expanded and Cornucopia More Crops. Thanks to Celjhyn.

**New: Cleaner Sewer is supported.** A save with LemurKat's Cleaner Sewer loads as fast as one without it, on its own or beside East Scarp or Stardew Valley Expanded.

**Changed: mods without support are left out.** Items, shop lines, fishing spots and maps from a mod The Longest Year has no support for are no longer read, so a board won't ask for them and they don't count as a way to get anything. A board from another bundle mod that names such an item has that slot swapped. The first load with a new set of mods works things out once, with a progress card on screen, and remembers it.

**Fixed: no weekly screen after passing out on a modded map.** Passing out and waking where a mod plays a scene (East Scarp's inn) could leave the morning with no weekly screen and no HUD until you saved and reloaded. Thanks to Celjhyn.

**Fixed: the Winter Star bundle was due in Fall.** On a Remixed board the Fall checkpoint asked for one Winter Star item, and Stuffing was the only one that could be had by then. Nothing in the Winter Star bundle is due before Winter now. Thanks to pitytheviolins.

**Fixed: Artifact bundles asking for a pile of Chewing Sticks.** Chewing Stick, the Dwarf Scrolls, Ancient Seed and Prehistoric Scapula are now asked for in a fixed amount. An Extreme board could ask for six or seven Chewing Sticks.

## 1.2.38

**Fixed: a new farm on Hard or Extreme rolled its first board with Normal's timing.** The first board of a new Hard or Extreme farm was built with Normal's idea of when each item can be had: later deadlines, no Sneak Peek dishes, and Normal's limit on legendary fish. A new farm's first board is now rolled at the difficulty you picked, so a first loop on Hard or Extreme is harder than it was. Boards already rolled are not changed.

## 1.2.37

**Fixed: keeping the bus skipped the Vault.** With Keep Bus Unlocked, the Vault goal showed as met every season with nothing paid. The gift keeps the bus running and nothing more, so the Vault bundles are paid like any other. If you own it, the Vault goal will show as owed again after you update. Thanks to JazzDaxx.

**Fixed: the Traveling Cart could sell Ms. Angler.** The cart's rare late-game slot could offer the five Extended Family legendary fish. It never offers them now. Thanks to tanky24u.

**Fixed: Rare Crops gave no real choice, and its crops weren't rare.** It showed two crops and needed one, so it came due with the easier crop and the other never mattered. It now shows six and needs four, and it only asks for crops grown from seeds Pierre doesn't shelve in year 1: Strawberry, Coffee Bean, Sweet Gem Berry, Ancient Fruit, Starfruit, Beet, Rhubarb, Unmilled Rice, Garlic, Red Cabbage, Artichoke, Carrot, Summer Squash, Broccoli and Powdermelon. Thanks to JazzDaxx.

**Fixed: a bundle could be due before its dried fruit or smoked fish could be made.** A season checkpoint now counts a dried or smoked slot from the season of the fruit or fish it names.

**Changed: winning the year needs every Vault bundle paid.** Winter's checkpoint asks for every Vault bundle on your board, which is five or six on Hard and Extreme where it used to ask for four. A board finished early doesn't end the year until the Vault is paid too.

**Changed: bundles that needed two items now need three.** Adventurer's, Fish Farmer's, Forager's, Master Fisher's, Winter Star and Gil's Trophies show four items and need three. Easy needs two, where it used to drop to one.

**Changed: smaller asks for crops whose seeds you can't buy.** Carrot, Summer Squash, Broccoli and Powdermelon top out at 12 on Normal. Unmilled Rice is sized from the Rice Shoots a year can find, since Pierre doesn't sell them until year 2.

The bundle changes apply to boards rolled after you update. A board you keep at the rewind is rebuilt with these rules, so a few of its asks may change.

## 1.2.27

**Changed: the Herd Book only takes animals it can bring back.** A slot takes an animal only once you own the keep for its building, like Keep Coop for a chicken or Keep Big Coop for a duck. The Herd Book tab stays out of the Keeping Book until you have a slot you can use, and the JP shop sells a slot only after that keep and names the one it needs. An animal already waiting in your book stays there. Thanks to tanky24u.

## 1.2.25

**Fixed: a weekly goal could ask for a dried fruit you can't make yet.** A Dried Fruit or Smoked Fish goal now waits until the fruit or fish it names can be had, so Dried Cranberries are no longer a Summer goal. The weekly quest and the theme cards also name the fruit or fish now, where they used to say only "Dried" or "Smoked". Thanks to tanky24u.

**Fixed: taking a waiting animal out of the Herd Book lost it without a warning.** An animal that is waiting in the Herd Book for its building is not on your farm. Taking it out removes it for good, and the Herd Book now says so before you confirm. Thanks to tanky24u.

**New: the Junimo Shrine shows the Junimo Points you've earned this loop.** The Active tab of the shrine on your farm lists this loop's JP so far and where it came from: bundles, rooms, weekly themes, shrine goals and checkpoints. Thanks to tanky24u for the idea.

## 1.2.21

**Fixed: bundles asked for dishes you can't cook in year 1.** On Easy and Normal, bundles no longer ask for dishes like Pink Cake, whose recipe only airs as a Sneak Peek of next year's cooking show, unless you've kept that recipe in your Cookbook. Hard and Extreme still ask for them. On Easy, Home Cook's Feast could also ask for dishes with no way to get them at all. It can't any more. Thanks to Nijah.

**Fixed: the same bundle reward could turn up again and again.** The Longest Year's own bundles now take an unused reward from their room's normal rewards, so a board no longer hands out two Kegs or two Preserves Jars. With Random bundle rewards on, each bundle draws from its own room's rewards first, and no reward repeats on a board until all of them have been handed out. Thanks to Nijah.

**Fixed: a board could have several bundles about the same thing.** A board now has at most one cooking bundle, one artisan goods bundle and one minerals bundle whenever there are others to pick from. Seasonal crop and foraging bundles are not affected. A board you keep at the rewind is rebuilt with these rules, so a few of its asks may change. Thanks to Nijah.

**New: pin the upgrades you're saving for.** Press Y or right-click an upgrade in the Junimo Shrine to pin it. Pinned upgrades sit at the top of their tab, in the JP shop at the rewind and on the Plan tab of the shrine on your farm. A line above the list tells you how many of your pins you can afford and how much more JP the next one needs. Thanks to Nijah for the idea.

**New: a recap at the end of each loop.** Before the JP shop, one page shows the JP you earned and where it came from, how many bundles you finished, how many donations were still needed and what the darkness did. It also suggests up to three upgrades based on the asks you missed, or on the board you're keeping. Suggested upgrades are marked with a green ! in the shop.

**New: easier shopping in the Junimo Shrine.** Each tab shows how many of its upgrades you own. Hovering an upgrade with more tiers shows the next ones and what the rest cost. An Affordable only box (LT on a controller) hides what you can't buy yet. On the Plan tab, upgrades you can't afford are faded, like in the shop.

## 1.2.15

**Fixed: a kept skill level's recipes showed up a day late.** Keeping a skill level through a rewind brought the level back, but the recipes that level unlocks, like the Scarecrow at Farming 1, only appeared after your first sleep. They are now there from the first morning. Thanks to JazzDaxx.

**New: the Keeping Book's recipe picker sorts recipes by where they come from.** With mods that add recipes, a row of tabs above the picker shows one source at a time: the base game's recipes first, then each supported mod's, then other mods' and all of them, each sorted A to Z. LB and RB, left and right on the tab row, or a click switch tabs. Recipes now show their proper names instead of a mod's internal id.

## 1.2.12

**Fixed: Sword and Sorcery's offhand weapon stayed equipped through the rewind.** Equipment slots that other mods add through SpaceCore, like Sword and Sorcery's offhand weapon and armor slots, kept their items into every new loop. They now empty with your boots and rings, and Keep Worn Gear keeps them. Thanks to Celjhyn.

**Fixed: a controller could not move down the Junimo Shrine's rows.** On the shrine on your farm, pressing down never left the first row. Up and down now move through the rows, scroll the list at its ends, and go back up to the tabs. The JP shop at the rewind moves the same way. Thanks to Celjhyn.

**Fixed: some mods' fish were left out when sizing fish asks.** A mod that writes its fishing rules in lower case, like Alchemistry, had its fish ignored, so the fish asked for could be larger than what you can really catch with that mod installed. Those fish now count.

## 1.2.7

**Fixed: the save after a rewind could freeze with Ultra Smooth.** On a large mod list the game hung on the first save after a rewind while Ultra Smooth's memory cleanup was on. The Longest Year now clears the way before that save. Thanks to Celjhyn.

**Fixed: Defense Division's characters said goodbye right after a rewind.** The mod's stay timer was wiped while its scenes stayed seen, so the goodbye letter came early. Mod countdowns like this now start over each loop. Thanks to Celjhyn.

## 1.2.6

**New: six more Cornucopia crops can be asked for.** With Cornucopia More Crops and Item Extensions installed, Sugar Beet, Asparagus, Chickpea, Zucchini, Barley and Celery can now turn up on a board with mod items allowed. Their seeds only come out of Mixed Seeds in year 1, so the amount asked is sized from how many Mixed Seeds you can gather and how likely each seed is. Bags you save carry over to later seasons, and a board that asks for several of these crops shares the bags between them.

## 1.2.5

**New: Seven Deadly Sins is supported.** The Longest Year now knows the mod's crops, fish, machines and shops, and when each can first be reached. The mod's own way into the Secret Woods opens them in week 1. Thanks to SylviaStormsinger.

**New: two shrine keeps for Seven Deadly Sins.** Keep Cliff Road (350 JP) and Keep Old Mine Open (1,000 JP). They are only shown with the mod installed.

**Changed: Unlockable Bundles progress rewinds with the loop.** Paid bundles, their wallet currencies and prize machine progress carried into every later loop. They now reset at the rewind.

**Changed: Keep Minecarts opens Deep Woods early.** With Deep Woods installed and Keep Minecarts owned, Deep Woods and the Secret Woods open in week 1.

**Fixed: Midnight Carp asked for in Summer.** Seven Deadly Sins lists the carp with no season in a cave that opens late. It is back to Fall and Winter. Thanks to SylviaStormsinger.

**Fixed: the Wolf Staff was lost after the first loop.** The pickup now resets with the loop, so the staff is in the woods again each time. Thanks to SylviaStormsinger.

**Fixed: Deep Woods could not be walked into with Stardew Valley Expanded.** The passage from the Secret Woods was walled off. It is open again.

**Fixed: Stardew Valley Expanded's western log stayed gone.** From the second loop the Secret Woods stood open on day 1. The log now comes back each loop.

**Fixed: Mixed Seeds odds with Cornucopia and Item Extensions.** The Cultivation upgrades, the Year-Two Seeds boost and Fall Artichoke Seeds had dropped to a seventh of their odds. They are back to normal.

## 1.2.4

**New: Deep Woods is supported.** The Longest Year now knows what the Deep Woods hold and how deep you have to go for it. Levels 1 to 9 open with the Secret Woods in week 4. From level 10 the woods hold Skull Cavern monsters, so those items wait until the mines are cleared. The rewind takes your Deep Woods progress back to a fresh game, and the unicorn's Stardrop can be won again each loop.

**New: Keep Stardrop (Unicorn).** A new shrine keep for 500 JP. The Deep Woods unicorn's Stardrop stays with you every loop. It is only shown with Deep Woods installed.

**Changed: Stardew Valley Expanded unlocks rewind with the loop.** SVE's story orders, Grandpa's Shed, the Summit shortcut and its three masteries carried into every later loop for free. They now wipe at the rewind like the base game's unlocks, and you can earn them again each loop.

**New: four shrine keeps for Stardew Valley Expanded.** Keep Cheese Mastery (150 JP), Keep Craft Mastery (350 JP), Keep Brewing Mastery (350 JP) and Keep Grandpa's Shed (1,800 JP). The shed comes back repaired and empty. They are only shown with SVE installed.

**Changed: Pierre's Special Order covers Cornucopia More Crops.** With that upgrade, Pierre also sells Cornucopia's year 2 seeds in year 1.

**Fixed: heart events in a mod's own maps replay each loop.** A heart event set in a place a mod adds stayed seen after the rewind and never played again. Heart events now replay wherever they happen.

**Fixed: the Secret Woods, the Sewer and the Witch's Swamp counted from day 1.** The darkness and the Traveling Cart treated their items as within reach on Spring 1. Secret Woods items now wait for week 4, the Sewer, the Mutant Bug Lair and Krobus's shop for week 7, and the Witch's Swamp for week 13, the weeks the board already opens them.

## 1.2.3

**Fixed: the Four Seasons Sampler could miss most of the year.** Coconut and Cactus Fruit have no season, and just one of them made the bundle count as covering all four, so it could roll with only Summer and Winter items. It now names at least three seasons, and those two don't count toward that. Your current board keeps its items until the next loop. Thanks to JazzDaxx.

**Fixed: tapper goods only checked for the Tapper, not the tree.** Fiddlehead Fern, Red Mushroom and Purple Mushroom could be asked for in Spring because the mod assumed you could tap a tree for them, but those trees only turn up with green rain or by chance in Fall. Fiddlehead Fern now comes due from Summer. Thanks to JazzDaxx.

**Changed: Red and Purple Mushroom now follow the mines.** With the tree route gone, they date from where you can really find them. Red Mushroom can be asked for from week 1, as a hard roll: a 10% find below floor 20, except on floors 40 to 79. Purple Mushroom can be asked for from week 3: a 5% find below floor 80.

## 1.2.2

**Fixed: SpaceCore skills carried through the rewind.** Luck Skill, Cooking, Archaeology and any other SpaceCore skill now reset at the rewind like the vanilla five. A carried Luck Skill level also counted toward mastery, so mastery could start too early. Thanks to SylviaStormsinger.

**Fixed: Exp Boost and Mastery Boost are decided skill by skill.** With a luck mod, your skill total could reach mastery while a skill was still under 10, and that skill lost its Exp Boost. Skill XP and mastery XP now scale separately, and a mastery level is announced once. Thanks to SylviaStormsinger.

**Fixed: Crash Course gives exactly what you paid for.** Exp Boost could stretch one bought level into several. Crash Course now skips Exp Boost and adds no mastery XP.

**Fixed: crop bundles no longer ask for things that aren't crops.** Fiber and wild seeds could turn up in Quality Crops and the season Crops bundles. They are out of the crop pool, and an open ask like that on your current board is swapped the next time you load. Thanks to elaineofshalott.

**Fixed: the rewind with larger mod lists.** The rewind's save no longer announces a second morning, even when another mod patches SMAPI's events, so Farm Type Manager can't spawn twice and block the next save. The new save folder now exists before the reload, so mods that need its path, like SpaceCore and Stardew Valley Expanded, no longer fail there. Thanks to Celjhyn.

**Fixed: safer saves when a mod leaves something behind.** An object the game can't save is set aside for the save and put back more reliably, even when the save fails. If a mod's character is what breaks a save, the log now names it and its mod.

**Fixed: the old farmhouse could show during the rewind.** A long stay in the Junimo Shrine could lift the black screen behind the menu.

**Fixed: the Keeping Book with a controller.** One press of A on an empty slot opened the picker and chose an entry at the same moment. It now opens the picker and waits for you. Thanks to Celjhyn.

**Changed: tab labels with a space are centered on their letters.** This is for the Herd Book tab's off-center label. Thanks to SylviaStormsinger.

## 1.2.1

**New: one Keeping Book.** The Cookbook, Craftbook and Herd Book are now one book with a tab for each page. Your old books turn into it the next time you load. Thanks to tanky24u for the idea.

**New: Banish.** At the rewind, the shrine's Foresight tab lets you spend JP to keep a bundle or an item off the next loop's board, up to two a loop. If the board can't be filled without it, your JP comes back. Thanks to RosemaryBagels for the idea.

**Changed: more time at the night festivals.** With Festivals cost hours on, the clock at Spirit's Eve and the Moonlight Jellies runs at half speed, so there is time to talk, shop and explore before the main event. Night festival clock speed in the settings goes as low as 10%. Thanks to Nijah.

**Fixed: weekly goals asked for fish that were out of season.** A map mod that lists a fish with a condition like "Summer, and not raining" made TLY think that fish was catchable all year, so a Spring goal could ask for Rainbow Trout. Thanks to Thrippa.

**Changed: the shrine's Gifts of the Junimos tab is now Gifts.** When it is empty, it tells you what fills it.

## 1.2.0

**New: Stardew Valley Expanded is supported.** The Longest Year now knows every SVE item: what you can reach in year 1, what sits behind the Community Center, Ginger Island or the Joja route, and for the year-2 content, when it opens and how hard it is. Boards and the fairness check no longer treat a post-Community-Center vendor as a day-1 shop.

**New: Cornucopia More Crops is supported.** Its crops, seeds, saplings and shop lines ship with their own answers, so a Cornucopia save loads as fast as a vanilla one.

**Fixed: crops whose seeds you cannot buy in year 1 no longer get a year-1 date.** Pineapple, Taro and the Joja crops were dated as if their seeds were on Pierre's shelf. Seeds from seed spots, festivals, the cart or the seed maker still count.

**New: crafted items have dates.** Fences, paths, fertilizers, sprinklers, totems, Field Snack, Tea Sapling and the rest are now dated from their recipe and ingredients. A recipe bought from a shop waits for that shop (Jack-O-Lantern for Spirit's Eve, Crystal Floor for the Sewer), and a recipe an event teaches waits for the event (Robin's Flute and Drum Blocks, the museum's Ancient Seeds).

**Fixed: the shipped answers are now used on every save.** Some modded saves computed their item answers on every load because the check that decides whether the stored answers fit depended on the order the game listed maps, or on which item a mod's random shop line happened to roll that day. Both are stable now.

**Changed: fish asks are sized from how often a fish really bites.** The bite rate of every fish at every spot is worked out when the answers are built and stored with them. A catch that lands under twice on a full day of fishing is luck, not a route the board can ask for.

**Changed: the Traveling Cart's random stock no longer counts as a route.** 142 items that only the cart could sell by chance were listed as obtainable. They are not, and the board no longer asks for them.

## 1.1.8

**Fixed: day 2 would not save after a rewind with Farm Type Manager packs.** The save right after the rewind made the game announce a second morning, so Farm Type Manager spawned its monsters twice and lost track of some. A ghost it forgot stayed in the world and stopped the next night's save. The rewind's save no longer counts as a new morning. Thanks to SylviaStormsinger for the report and the log.

**Fixed: bundles no longer count on a Desert Festival stall that may never open.** Each festival day picks two villagers at random to run a stall, so an item only one villager's stall sells or trades (Pierre's Squid, Leah's Hardwood) is luck, not something the board can expect you to get. The Egg Shop still counts, since it opens every day. Thanks to SylviaStormsinger.

**Fixed: "To The Beach" no longer stays in your quest log when you already have a rod.** Keeping your fishing rod through the rewind, or buying it as a focus card, skips Willy's beach scene so he doesn't hand you a second pole. That scene was also what closed his quest. Walking onto the beach now closes it. Thanks to tanky24u.

**Fixed: Qi gems and Casino coins now rewind with your gold.** Both stayed in your wallet through the rewind. Thanks to sarahwinchester97.

## 1.1.4

**Fixed: a settings tooltip named the wrong stall.** The Starting cart slots setting's tooltip said the cart stays empty on Hard and Extreme until you buy Cart Stall I. The first stall upgrade is Cart Stall II, and the tooltip now says so.

## 1.1.3

**Changed: loading a save is faster.** The base game's item routes now ship with the mod instead of being worked out on every load, which took several seconds. Nothing about how a board is built changed. If your mods change the game's data, TLY still works the routes out itself once and remembers them. Supported mods will get their own shipped answers over time.

**Changed: shipped item routes are tied to the mod version.** The routes that ship with the mod are only used by the TLY version they were made for. If the file and the mod ever disagree, TLY works the routes out itself once and remembers them, so an out-of-date file can never give a wrong board.

## 1.0.27

**New: the Traveling Cart brings Year 2 items.** Every cart visit has a 1 in 10 chance that one of its slots holds something a loop normally can't get before the Community Center is done: Garlic, Red Cabbage and Artichoke Seeds, Ginger Island crops and fish, Mr. Qi's goods, dishes whose recipe only airs in Year 2, and the same kinds of late-game items from your other mods. It is one chance per visit however many cart slots you have bought, and it only offers the kinds of things the cart already sells. Thanks to mysticalfairy25 for the idea.

**Fixed: the cart's special items show up again.** Rare Seed, Coffee Beans, the catalogues and the cart's other fixed items came after its random stock, so with TLY's cart slots they never made it onto the cart. Each one now takes a random slot like any other item. On the day the cart's guaranteed Red Cabbage Seeds visit comes up, the seeds always get a slot.
