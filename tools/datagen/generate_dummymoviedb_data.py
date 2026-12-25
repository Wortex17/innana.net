"""Fake movie/series database. Deterministic: the same seed and counts always give the same set.
Writes one full snapshot per generation into <out>/gen<n>/, like the dumps of a bulk source.
Each generation after the first adds, modifies and removes titles, listed in its changes.csv.
The first generation does not depend on the counts, and manifest.json is written last, once all generations are complete.
Usage: python3 generate_dummymoviedb_data.py [--seed 42] [--out <folder>] [--generations 1] [--added 10] [--modified 10] [--removed 10]"""
import argparse, csv, json, os, random, datetime as dt, unicodedata
from collections import Counter
ARGS=argparse.ArgumentParser(description="Writes titles.csv, actors.csv and episodes.csv of a fake movie/series database.")
ARGS.add_argument("--seed",type=int,default=42,help="Seed of the generated set (default: 42)")
ARGS.add_argument("--out",default=".",help="Folder to write the generation folders to, created if missing (default: the current folder)")
ARGS.add_argument("--generations",type=int,default=1,help="Number of generations (default: 1)")
ARGS.add_argument("--added",type=int,default=10,help="Titles added per generation after the first (default: 10)")
ARGS.add_argument("--modified",type=int,default=10,help="Titles modified per generation after the first (default: 10)")
ARGS.add_argument("--removed",type=int,default=10,help="Titles removed per generation after the first (default: 10)")
ARGS=ARGS.parse_args()
assert ARGS.generations>=1 and min(ARGS.added,ARGS.modified,ARGS.removed)>=0, "--generations must be at least 1, the counts at least 0"
SEED=ARGS.seed; OUT=ARGS.out; R=random.Random(SEED); TODAY=dt.date(2026,12,1)
# English | German | optional lang:original title.  First 14 per genre = movies, last 6 = series
TITLES={
"Science Fiction":"""Salt on the Ninth Moon|Salz auf dem neunten Mond
The Quiet Orbit|Die stille Umlaufbahn|fr:L'Orbite silencieuse
Kepler's Orphans|Keplers Waisen
Static Harbor|Hafen im Rauschen
A Second Sun for Marta|Eine zweite Sonne für Marta|es:Un segundo sol para Marta
Zero Hour Greenhouse|Gewächshaus Null
The Cartographer of Nowhere Space|Der Kartograf des Nirgendraums
Copper Rain|Kupferregen|ja:銅の雨
Last Shuttle to Oma|Letzte Fähre zu Oma|de:Letzte Fähre zu Oma
Tidelocked|Gebundene Rotation
The Memory Lender|Der Gedächtnisverleiher
Eleven Percent Gravity|Elf Prozent Schwerkraft
Signal from the Allotment|Signal aus dem Schrebergarten
We Were Satellites Once|Einst waren wir Satelliten
Hollow Station|Station Hohlraum
The Drift Protocol|Das Drift-Protokoll
Lagrange Street|Lagrangestraße|de:Lagrangestraße
Borrowed Atmosphere|Geliehene Atmosphäre
Colony Nineteen|Kolonie Neunzehn|ko:제19식민지
The Backup People|Die Ersatzmenschen""",
"Horror":"""The Well Keeps Count|Der Brunnen zählt mit
Mother of Moths|Mutter der Motten|es:Madre de polillas
Do Not Water the Garden|Gieß den Garten nicht
The Thirteenth Lodger|Der dreizehnte Untermieter
Bonewhite|Knochenweiß
What the Attic Said|Was der Dachboden sagte
The Lamb Door|Die Lammtür
Black Milk Creek|Schwarzmilchbach
The Choir Below|Der Chor darunter|it:Il coro di sotto
Teeth of Winter|Zähne des Winters|sv:Vinterns tänder
The Smiling Orchard|Der lächelnde Obstgarten
Hush, Little Harrow|Still, kleines Harrow
The Night Cradle|Die Nachtwiege|ja:夜のゆりかご
Tallow|Talg
Grimmond House|Haus Grimmond
The Salt Circle|Der Salzkreis
Room for One Under|Platz für einen darunter
Crowfeeder|Krähenfütterer
The Parish of Saint Nobody|Die Gemeinde Sankt Niemand
Sleep Clinic|Schlafklinik|ko:수면 클리닉""",
"Thriller":"""The Glass Alibi|Das gläserne Alibi
Forty Minutes to Trieste|Vierzig Minuten bis Triest|it:Quaranta minuti a Trieste
Dead Letter Office Nine|Postamt für Unzustellbares
The Understudy Killer|Der Mörder in zweiter Besetzung
Paper Hostage|Papiergeisel
Cold Ledger|Kaltes Hauptbuch
The Night Auditor's List|Die Liste des Nachtprüfers
Blind Junction|Blinde Kreuzung|fr:Carrefour aveugle
No Witness in Winterthur|Kein Zeuge in Winterthur|de:Kein Zeuge in Winterthur
The Seventh Passport|Der siebte Pass
A Quiet Extraction|Eine leise Bergung
Undertow Road|Sogstraße
The Man Who Sold Doors|Der Mann, der Türen verkaufte
Burn After Harbor|Brennen nach dem Hafen
Safehouse Row|Straße der sicheren Häuser
The Insider Hour|Die Stunde der Insider
Redacted|Geschwärzt
Port Authority Zero|Hafenbehörde Null
The Lisbon Silence|Das Schweigen von Lissabon|pt:O silêncio de Lisboa
Kill Fee|Ausfallhonorar""",
"Romance":"""Two Umbrellas in Ghent|Zwei Regenschirme in Gent
The Lemon Tree Agreement|Das Zitronenbaum-Abkommen|it:Il patto del limone
Letters to the Wrong Balcony|Briefe an den falschen Balkon
Almost Tuesday|Fast Dienstag
The Beekeeper's Second Wedding|Die zweite Hochzeit des Imkers
Love in the Lost and Found|Liebe im Fundbüro
Dancing with Mr. Okafor|Tanz mit Mr. Okafor
One Summer, No Refunds|Ein Sommer, kein Umtausch
The Last Ferry Home to You|Die letzte Fähre zu dir|fr:Le Dernier Ferry vers toi
Peach Season|Pfirsichzeit|ko:복숭아 계절
Kiss Me, Cartographer|Küss mich, Kartograf
The Piano Mover|Der Klavierträger
A Room with No Wi-Fi|Zimmer ohne WLAN
Slow Train, Warm Hands|Langsamer Zug, warme Hände|ja:遅い列車、あたたかい手
Marigold Lane|Ringelblumenweg
The Exes' Bakery|Die Bäckerei der Verflossenen
Hearts of Hollyfield|Herzen von Hollyfield
Second First Dates|Zweite erste Dates
Plus One, Minus You|Plus eins, minus du
Midnight at the Florist|Mitternacht beim Floristen|es:Medianoche en la floristería""",
"Drama":"""The Weight of Small Boats|Das Gewicht kleiner Boote
My Father's Orchard Keys|Die Gartenschlüssel meines Vaters
Winter Wages|Winterlohn|pl:Zimowa płaca
The Coal Singer|Die Kohlensängerin
A House Facing North|Ein Haus nach Norden|sv:Ett hus mot norr
What We Owe the River|Was wir dem Fluss schulden
The Tin Violin|Die Blechgeige
Ordinary Thunder|Gewöhnlicher Donner
Nine Days of Bread|Neun Tage Brot|fr:Neuf jours de pain
The Substitute Son|Der Ersatzsohn
Ashes for Eleanor|Asche für Eleanor
The Last Typist|Die letzte Schreibkraft
Below the Mill|Unterhalb der Mühle|de:Unterhalb der Mühle
Long Division|Schriftliche Division
The Halloran Estate|Der Nachlass Halloran
Ward Seven|Station Sieben
Harbor Lights Hospital|Klinik am Hafenlicht
Inheritance Tax|Erbschaftsteuer
The Quarry Years|Die Steinbruchjahre
Family Court|Familiengericht|es:Juzgado de familia""",
"Comedy":"""My Landlord Is a Ghost Writer|Mein Vermieter ist Ghostwriter
The Wrong Priest|Der falsche Priester|it:Il prete sbagliato
Four Weddings and a Food Truck|Vier Hochzeiten und ein Imbisswagen
Grandpa Goes Viral|Opa geht viral|de:Opa geht viral
The Accidental Mayor|Der Bürgermeister wider Willen
Sorry About the Llama|Entschuldigung wegen des Lamas
Out of Office Forever|Für immer abwesend
The Discount Heist|Der Rabatt-Coup
Yoga for Criminals|Yoga für Kriminelle
Uncle Bernard's Submarine|Onkel Bernards U-Boot|fr:Le Sous-marin de tonton Bernard
Best Man Overboard|Trauzeuge über Bord
Too Many Kevins|Zu viele Kevins
The Neighbourhood Botch|Die Nachbarschaftspanne
Karaoke Monks|Karaoke-Mönche|ja:カラオケ坊主
Human Resources and Other Animals|Personalabteilung und andere Tiere
The Mediocre Seven|Die mittelmäßigen Sieben
Flat Four|Wohnung vier
Dad Jokes: The Trial|Flachwitze: Der Prozess
Reception|Am Empfang
Pub Quiz Champions|Kneipenquiz-Meister""",
"Fantasy":"""The Lantern Thief of Osterwyck|Der Laternendieb von Osterwyck
A Crown of River Glass|Eine Krone aus Flussglas
The Clockmaker's Dragon|Der Drache des Uhrmachers|de:Der Drache des Uhrmachers
Thornmother|Dornenmutter
The Boy Who Borrowed Winter|Der Junge, der sich den Winter lieh|sv:Pojken som lånade vintern
Seven Keys to Emberfall|Sieben Schlüssel nach Glutfall
The Paper Kingdom|Das Papierkönigreich|ja:紙の王国
Whalebone Tower|Der Walbeinturm
The Hedge Witch's Apprentice|Der Lehrling der Heckenhexe
Moonpetal|Mondblüte|zh:月之花瓣
Of Moss and Iron|Von Moos und Eisen
The Last Giant of Harrowdeep|Der letzte Riese von Harrowdeep
Inkblood|Tintenadern
The Ferryman's Daughter|Die Tochter des Fährmanns|pl:Córka przewoźnika
The Ashen Throne|Der aschene Thron
Chronicles of Velmoor|Die Chroniken von Velmoor
Runebreakers|Runenbrecher
The Court of Foxes|Der Hof der Füchse|ko:여우의 궁정
Saltwitch|Salzhexe
Wyrmwood Academy|Akademie Wyrmwood""",
"Action":"""Terminal Velocity Avenue|Allee der Endgeschwindigkeit
Iron Pilgrim|Eiserner Pilger
Nine Bullets North|Neun Kugeln nordwärts
The Concrete Wolf|Der Betonwolf|pl:Betonowy wilk
Fists of the Night Market|Fäuste des Nachtmarkts|zh:夜市之拳
Hard Rain Protocol|Protokoll Starkregen
Diesel Saints|Dieselheilige
Runway Seven Is Burning|Landebahn sieben brennt
The Marseille Payback|Die Marseille-Vergeltung|fr:La Revanche de Marseille
Bulletproof Bride|Die kugelsichere Braut
Overpass|Überführung
Thunder Freight|Donnerfracht
One Man Convoy|Ein-Mann-Konvoi
Sledgehammer Sunday|Vorschlaghammer-Sonntag
Strike Unit Delta-9|Einsatzgruppe Delta-9
The Getaway School|Die Fluchtwagenschule
Harbor Squad|Hafenkommando|de:Hafenkommando
Vanguard Nine|Vorhut Neun
Ransom City|Stadt des Lösegelds
Double Barrel|Doppellauf""",
"Documentary":"""The Secret Life of Car Parks|Das geheime Leben der Parkhäuser
Yeast: A Love Story|Hefe: Eine Liebesgeschichte
The Last Lighthouse Keepers|Die letzten Leuchtturmwärter
Ten Thousand Pigeons|Zehntausend Tauben|nl:Tienduizend duiven
Concrete Dreams|Betonträume|de:Betonträume
The Woman Who Mapped the Fog|Die Frau, die den Nebel kartierte
Glacier, Interrupted|Gletscher, unterbrochen
Vinyl Never Sleeps|Vinyl schläft nie
The Great Stapler War|Der große Heftklammerkrieg
Salt Roads|Salzstraßen|es:Caminos de sal
Tiny Bridges|Winzige Brücken
How to Build a Mountain|Wie man einen Berg baut
Referee|Schiedsrichter
The Moss Archive|Das Moosarchiv
Night Trains of Europe|Nachtzüge Europas|fr:Trains de nuit d'Europe
Deep Kitchen|Tiefe Küche
Wild Suburbia|Wilde Vorstadt
Forgotten Machines|Vergessene Maschinen
The Weather Makers' Diary|Tagebuch der Wettermacher
Lost Stadiums|Verlorene Stadien""",
"Mystery":"""The Vicar's Missing Hour|Die verlorene Stunde des Vikars
Murder at the Origami Club|Mord im Origami-Club|ja:折り紙クラブ殺人事件
The Blue Suitcase|Der blaue Koffer|es:La maleta azul
Who Killed the Weatherman?|Wer tötete den Wetterfrosch?
The Eighth Clock|Die achte Uhr
A Stranger in Room Twelve|Ein Fremder in Zimmer zwölf
The Dovecote Affair|Die Taubenschlag-Affäre
Footprints in Flour|Fußspuren im Mehl|fr:Empreintes dans la farine
The Vanishing of Agnes Pell|Das Verschwinden der Agnes Pell
Half a Fingerprint|Ein halber Fingerabdruck
The Chess Player's Widow|Die Witwe des Schachspielers
Low Tide, High Stakes|Ebbe mit hohem Einsatz
The Archivist|Der Archivar
Nobody Leaves Larkspur|Niemand verlässt Larkspur
Inspector Quill|Inspektor Quill
The Marsh Murders|Die Moormorde|de:Die Moormorde
Cold Case Copenhagen|Kalter Fall Kopenhagen|da:Kolde spor i København
Miss Featherstone Regrets|Miss Featherstone bedauert
The Locked Village|Das verschlossene Dorf
Seven Suspects|Sieben Verdächtige"""}
# same title, different work: (title, genre of the second/third work); all of these are movies
DUPES=[("The Blue Suitcase","Thriller"),("Copper Rain","Drama"),("Bonewhite","Mystery"),("Peach Season","Comedy"),("Overpass","Drama"),
("The Archivist","Horror"),("The Archivist","Science Fiction"),("Iron Pilgrim","Action"),("Redacted","Comedy"),("The Salt Circle","Fantasy")]
# heroes ; setups (long ~ short) ; twists ; taglines
P={
"Science Fiction":("""stranded engineer;retired pilot;junior xenobiologist;cargo smuggler;station medic;disgraced physicist;colony schoolteacher""",
"""intercepts a transmission that appears to have been sent forty years in the future~receives a message from the future
is the only one awake when the ship changes course on its own~wakes up alone on a ship with its own plans
discovers that the colony's oxygen logs have been falsified for a decade~uncovers a lie that keeps a colony breathing
agrees to test a device that swaps memories between strangers~trades memories with a total stranger
finds an abandoned vessel that still has fresh coffee on the bridge~boards a ghost ship that isn't quite empty
has six days to restart a failing artificial sun~races to relight a dying sun
befriends an outdated maintenance robot with a dangerous secret~teams up with a robot nobody wanted""",
"""The closer the answer gets, the less the laws of physics seem to agree;Someone on board would rather let everyone die than reveal the truth;Back on Earth, nobody admits the mission ever existed;What begins as a repair job turns into a first contact""",
"""Space was the easy part.;Some signals should stay unanswered.;Gravity is a promise.;The future called. It wants its people back."""),
"Horror":("""night nurse;grieving widower;young caretaker;folklore student;failed novelist;village priest;estate agent""",
"""moves into a remote farmhouse where every mirror has been painted over~moves into a house without mirrors
starts hearing a lullaby through the walls at exactly 3:12 each night~hears a lullaby nobody is singing
unearths a row of tiny graves behind the old school~digs up something behind the old school
inherits a doll collection that is always one piece larger in the morning~inherits dolls that keep multiplying
returns to a hometown where nobody seems to have aged~comes home to a town that never aged
is hired to watch over a house whose owners forbid opening the cellar~is told never to open the cellar
records a local ritual that was never meant to be seen~films a ritual meant to stay hidden""",
"""By the time the first neighbour disappears, leaving is no longer an option;The locals know exactly what is happening, and they are relieved it chose someone else;Each night the thing in the dark learns another word;Old photographs suggest this has all happened before""",
"""It already knows your name.;Lock the door. It won't help.;Some houses are hungry.;Don't count the shadows."""),
"Thriller":("""forensic accountant;burned-out negotiator;court interpreter;former spy;night-shift taxi driver;investigative reporter;border officer""",
"""finds a colleague's name on a payment list for contract killings~finds a familiar name on a hit list
receives a phone call from a person declared dead two years ago~gets a call from a dead man
has until sunrise to deliver a briefcase that must not be opened~has one night to deliver a sealed briefcase
is framed for leaking documents that nobody was supposed to know about~is framed for the leak of the decade
witnesses an abduction that the police insist never took place~sees a crime the police deny
wakes up in a foreign hotel with someone else's passport~wakes up with someone else's identity
is forced to work for the very people under investigation~is blackmailed into switching sides""",
"""Every ally has a price, and most have already been paid;The trail leads straight back to the one person above suspicion;With the clock running down, the truth becomes the most dangerous weapon of all;Soon it is unclear who is hunting whom""",
"""Trust is a loaded weapon.;Everyone has a price.;The truth has a deadline.;Run first. Ask later."""),
"Romance":("""overworked baker;shy librarian;divorced architect;travelling musician;wedding photographer;small-town vet;train conductor""",
"""keeps receiving love letters meant for the previous tenant~falls for letters meant for someone else
has to share a holiday cottage with a former best friend~is stuck in a cottage with an old friend
makes a bet to stay single for exactly one summer~swears off love for one summer
pretends to be engaged to save the family business~fakes an engagement to save the shop
meets the same stranger in five different cities~keeps running into the same stranger
returns home to sell a house and runs into a first love~comes home and meets a first love again
takes dance lessons to impress entirely the wrong person~learns to dance for the wrong person""",
"""Neither of them planned on staying, and neither can quite manage to leave;But a job offer overseas arrives at the worst possible moment;What starts as a convenient lie becomes harder to call off by the day;It would all be simple if the past did not keep ringing the doorbell""",
"""Love doesn't check the timetable.;Wrong address. Right person.;Some detours are worth it.;Say it before the train leaves."""),
"Drama":("""retired miner;young mother;struggling teacher;ageing boxer;farmer's daughter;hospital porter;exiled poet""",
"""returns to care for a parent who no longer recognises anyone~goes home to a parent who has forgotten
fights to keep the family workshop open through a bitter winter~fights for the family workshop
takes in a teenager with nowhere else to go~opens the door to a runaway teen
uncovers a letter that rewrites the family history~finds a letter that changes everything
must testify against a lifelong friend~is asked to testify against a friend
loses everything in a flood and starts again next door to an old rival~starts over beside an old rival
tries to reconcile two brothers who have not spoken in twenty years~tries to end a twenty-year silence""",
"""Slowly, old wounds give way to something resembling forgiveness;The price of honesty turns out to be higher than anyone expected;Over the course of one year, a whole community has to decide what it stands for;In the end, it is the small gestures that weigh the most""",
"""Some debts are not paid in money.;Home is what's left.;Every family has a silence.;The hardest road leads back."""),
"Comedy":("""unemployed magician;hopeless wedding planner;overconfident intern;retired bank robber;nervous driving instructor;failed influencer;substitute priest""",
"""is mistaken for a famous consultant and hired on the spot~gets hired by mistake
accidentally wins an election nobody wanted to win~wins an election by accident
has 24 hours to replace a stolen wedding cake and a missing groom~loses the cake and the groom
inherits a bankrupt zoo and one very opinionated llama~inherits a zoo and a rude llama
agrees to share a flat with three people who are all in hiding~moves in with three fugitives
attempts the least well-planned robbery in the city's history~plans a truly terrible heist
has to train a village football team that has never scored~coaches a team that can't score""",
"""Naturally, telling the truth is never seriously considered;Things get worse when the in-laws arrive two days early;Every solution creates at least three new problems;Against all odds, and most of the evidence, it might even work""",
"""What could possibly go right?;Bad ideas. Great company.;Professionally clueless.;The plan was never the plan."""),
"Fantasy":("""runaway princess;blacksmith's apprentice;banished witch;blind mapmaker;orphaned thief;reluctant knight;temple scribe""",
"""steals a lantern that shows the way to people who have been forgotten~steals a lantern that finds the forgotten
strikes a bargain with a dragon that collects names instead of gold~bargains with a name-eating dragon
must carry the last seed of a dying forest across three kingdoms~carries the last seed of a dying forest
wakes a sleeping giant beneath the capital~wakes the giant under the city
learns that the royal family has been dead for a hundred years~learns the king has long been dead
is chosen by a sword that refuses to be used for killing~is chosen by a pacifist sword
opens a door that only exists during snowfall~finds a door that exists only in snow""",
"""But the old magic demands a price, and it has started to collect;Three armies are already on the road, and none of them is on the right side;To break the curse, someone will have to remember what everyone else swore to forget;The prophecy, it turns out, was badly translated""",
"""Every crown has a crack.;Magic remembers.;The old roads are waking.;Not all doors want to be opened."""),
"Action":("""ex-commando;disavowed agent;street racer;bodyguard;long-haul trucker;demolition expert;suspended detective""",
"""has ninety minutes to cross a city controlled by five rival gangs~crosses a city of enemies in 90 minutes
takes one last job escorting a witness who doesn't want to be saved~escorts a witness who won't cooperate
discovers that the hijacked freight train is carrying more than gold~boards a hijacked train
goes to war with the syndicate that burned down the family garage~takes revenge on a crime syndicate
must land a sabotaged plane with a killer on board~is stuck on a sabotaged plane
is pulled out of retirement when an old unit starts dying one by one~returns when old comrades start dying
breaks into the most secure prison in the country, on purpose~breaks into prison on purpose""",
"""They took the wrong keys, the wrong car and the wrong person;The only way out leads straight through the front door;Backup is not coming, and the ammunition is running low;An old enemy turns out to be the only one left to trust""",
"""No brakes. No backup.;This time it's logistical.;Bring a bigger hammer.;He was off duty. Was."""),
"Mystery":("""retired inspector;crossword editor;village doctor;insurance investigator;hotel pianist;amateur botanist;junior constable""",
"""notices that a suicide note was written by someone left-handed, unlike the victim~spots the flaw in a suicide note
arrives at a dinner party where the host has been dead for hours~arrives at dinner to find the host dead
is sent a key with no address and a photograph of a stranger~receives a key and a stranger's photo
reopens a disappearance that the whole village would rather forget~reopens a case the village buried
finds the same obituary printed three weeks before the death~reads an obituary three weeks too early
is snowed in with six guests, one of them using a false name~is snowed in with a liar
buys an antique clock with a confession hidden inside~finds a confession inside a clock""",
"""Everyone has an alibi, and every alibi has a hole in it;The second body makes it clear that the first was a mistake;The solution has been hanging on the wall the entire time;One of the witnesses is lying, and another is lying about that""",
"""Everyone is hiding something.;The clue was in the invitation.;Tea first. Then murder.;Nobody leaves."""),
"Documentary":("",
"""the people who keep a vanishing trade alive~Meet the last people of a vanishing trade
an unlikely obsession and the community built around it~One strange obsession, one devoted community
a forgotten place and the generations it shaped~The story of a place everyone forgot
the hidden systems that everyday life quietly depends on~A look at the systems nobody notices
a decades-old dispute that still divides a small town~A tiny dispute that split a town
one family's attempt to preserve what others threw away~One family saves what others discard
the scientists racing to record something before it disappears~Scientists race against disappearance""",
"""Shot over four years, it combines rare archive footage with candid interviews;Patient, funny and unexpectedly moving, it lets its subjects speak for themselves;Previously unseen recordings reveal how much has been lost, and what might still be saved;Without narration, the film finds drama in the smallest details""",
"""Look closer.;True, unfortunately.;Nobody asked. We went anyway.;The story behind the ordinary.""")}
SECOND={"Science Fiction":["Thriller","Drama","Adventure"],"Horror":["Mystery","Thriller"],"Thriller":["Crime","Action","Drama"],"Romance":["Comedy","Drama"],"Drama":["Family","History","Romance"],"Comedy":["Family","Crime","Romance"],"Fantasy":["Adventure","Family","Animation"],"Action":["Thriller","Crime","Adventure"],"Documentary":["History","Nature"],"Mystery":["Crime","Drama","Thriller"]}
VARIANT={"Science Fiction":["Sci-Fi","SciFi","SF"],"Horror":["horror","Scary Movies"],"Thriller":["thriller","Suspense"],"Romance":["Love & Romance","romance"],"Drama":["drama","Dramas"],"Comedy":["Comedies","comedy"],"Fantasy":["Fantasy & Magic","fantasy"],"Action":["Action/Adventure","action"],"Documentary":["Docu","Documentaries","Non-Fiction"],"Mystery":["Crime/Mystery","Whodunit"]}
KW={"Science Fiction":"space;robot;time;isolation;colony;ai","Horror":"haunting;ritual;village;night;curse;house","Thriller":"conspiracy;blackmail;chase;identity;corruption","Romance":"summer;letters;second chance;small town;travel","Drama":"family;loss;community;memory;work","Comedy":"mistaken identity;chaos;friendship;wedding;heist","Fantasy":"magic;dragon;quest;kingdom;prophecy","Action":"revenge;chase;explosion;heist;ex-soldier","Documentary":"real people;archive;craft;science;history","Mystery":"murder;detective;secret;village;clue"}
LANG={"en":"English","de":"German","fr":"French","es":"Spanish","it":"Italian","ja":"Japanese","ko":"Korean","sv":"Swedish","pl":"Polish","pt":"Portuguese","zh":"Chinese","nl":"Dutch","da":"Danish"}
CTRY={"en":[("United States","US")]*5+[("United Kingdom","GB")]*3+[("Canada","CA"),("Australia","AU"),("Ireland","IE")],"de":[("Germany","DE"),("Germany","DE"),("Austria","AT")],"fr":[("France","FR"),("Belgium","BE")],"es":[("Spain","ES"),("Mexico","MX"),("Argentina","AR")],"it":[("Italy","IT")],"ja":[("Japan","JP")],"ko":[("South Korea","KR")],"sv":[("Sweden","SE")],"pl":[("Poland","PL")],"pt":[("Portugal","PT")],"zh":[("Taiwan","TW"),("Hong Kong","HK")],"nl":[("Netherlands","NL")],"da":[("Denmark","DK")]}
F="Alma Bruno Clara Dario Edith Felix Greta Hugo Ines Jonas Kaia Leon Mira Nils Olive Pavel Rosa Stefan Tessa Umar Vera Wendell Yara Zeno Amara Callum Delia Emeka Freya Gideon Hana Ivo Joan Kofi Lena Marcus Nadia Otis Priya Rafael Sunniva Theo".split()
L="Abernall Brandvik Castellow Dorrance Eklund Farrowby Grieshaber Hollinder Ibekwe Jarnefeld Kowalczuk Lindqvister Marchetto Nakagori Okonedu Pellworth Quintrell Rosenhain Sandoval-Reyes Thackery Ulvang Vandermolen Wexcombe Yamashiro Zielonka Ashdown Bellweather Cho Dragomirov Esposti Fairlamb Gunnarson Hartigan Iyengar".split()
opts=lambda s,sep:[x.strip() for x in s.strip().split(sep)]
art=lambda s:("an " if s[0] in "aeiou" else "a ")+s
cap=lambda s:s[0].upper()+s[1:]
def name(used):
    while 1:
        n=f"{R.choice(F)} {R.choice(L)}"
        if n not in used: used.add(n); return n
def write(folder,fn,rows):
    os.makedirs(os.path.join(OUT,folder),exist_ok=True)
    with open(os.path.join(OUT,folder,fn),"w",newline="",encoding="utf-8") as f:
        w=csv.DictWriter(f,rows[0].keys()); w.writeheader(); w.writerows(rows)

# ---- people. 140 actors: 126 distinct names + 14 namesakes (one name is shared by three)
used=set(); names=[name(used) for _ in range(126)]; names+=names[:13]+[names[0]]
actors=[]; births={}
for n in names:
    while 1:
        y=R.choice([R.randint(1932,1960),R.randint(1955,1985),R.randint(1975,2003)])
        if all(abs(y-b)>=3 for b in births.get(n,[])): break
    births.setdefault(n,[]).append(y); actors.append([n,y])
R.shuffle(actors); A=[]
for i,(n,y) in enumerate(actors,1):
    c=R.choice([c for v in CTRY.values() for c in v]); d=dt.date(y,R.randint(1,12),R.randint(1,28))
    dy=R.randint(y+62,y+92) if y<1955 else None
    A.append(dict(actor_id=f"A{i:04d}",name=n,sort_name=", ".join(reversed(n.split(" ",1))),birth_date=d.isoformat(),birth_year=y,death_year=dy if dy and dy<2026 else "",gender=R.choice(["F","M","F","M","X"] if R.random()<.15 else "FM"),nationality=c[0],country_code=c[1],popularity=round(R.lognormvariate(2,.8),2)))
AID={a["actor_id"]:a for a in A}; use=Counter()
crew=[name(used) for _ in range(70)]; studios=["Bramble & Finch Pictures","Northlight Films","Tin Whale Studios","Ostrava House","Paper Lantern Productions","Second Moon Media","Grauwacke Film","Pelican Row","Halfpenny Pictures","Red Kiln Entertainment"]
nets=["Channel Nought","StreamHarbor","Kanal Vier","Ember+","PublicVision One","Orbit TV"]

# ---- titles
work=[]; by={}
for g,t in TITLES.items():
    ls=t.split("\n"); assert len(ls)==20,(g,len(ls))
    for i,l in enumerate(ls):
        p=l.split("|"); lc,o=p[2].split(":",1) if len(p)>2 else ("en",p[0])
        work.append(["movie" if i<14 else "series",g,p[0],p[1],lc,o]); by[p[0]]=p[1]
for t,g in DUPES: work.append(["movie",g,t,by[t],"en",t])
R.shuffle(work); taken={}; combos=set(); T=[]; E=[]; deck={}; IDS=Counter()
def next_id(prefix,width):
    IDS[prefix]+=1; return f"{prefix}{IDS[prefix]:0{width}d}"
def draw(k,seq):
    if not deck.get(k): deck[k]=list(seq); R.shuffle(deck[k])
    return deck[k].pop()
# one title row and its episodes, released up to the given day
def make_title(tid,ty,g,t,de,lc,o,today):
    m=ty=="movie"; eps=[]
    while 1:
        y=R.choice([R.randint(1964,1999),R.randint(1995,2026),R.randint(2008,2026)]) if m else R.randint(1994,2026)
        if y not in taken.get(t,[]): break
    taken.setdefault(t,[]).append(y); rd=min(dt.date(y,1,1)+dt.timedelta(R.randint(0,363)),today)
    her,setu,tw,tag=P[g]
    while 1:
        h=draw(g+"h",opts(her,";")) if her else ""; s=draw(g+"s",opts(setu,"\n")); x=draw(g+"t",opts(tw,";"))
        if (h,s,x) not in combos: combos.add((h,s,x)); break
    sl,ss=s.split("~")
    if her:
        who=f"{R.choice(F)} {R.choice(L)}"
        desc=R.choice([f"{who}, {art(h)}, {sl}. {x}.",f"{cap(art(h))} named {who} {sl}. {x}.",f"{who} is {art(h)} who {sl}. {x}."])
        short=f"{cap(art(h))} {ss}."
    else:
        kind="film" if m else "series"
        xx=x if m else x.replace("the film","the series"); desc=f"{R.choice(['A portrait of','This documentary '+kind+' follows','An intimate look at'])} {sl}. {xx}."; short=ss+"."
    ctry,cc=R.choice(CTRY[lc]); g2=R.sample(SECOND[g],R.choice([0,1,1,2])); gs=[g]+g2
    # cast: least-used eligible actors are favoured, but a few stars keep coming back
    el=[a for a in A if 18<=y-a["birth_year"]<=78 and (a["death_year"]=="" or a["death_year"]>=y)]
    n=min(R.randint(3,5),len(el)); cast=[]
    while len(cast)<n:
        a=min(R.sample(el,min(4,len(el))),key=lambda a:use[a["actor_id"]]) if R.random()<.6 else R.choice(el)
        if a not in cast: cast.append(a); use[a["actor_id"]]+=1
    rt=(R.randint(62,104) if g=="Documentary" else R.randint(82,164)) if m else R.choice([24,28,42,45,52,58])
    rating=round(min(9.4,max(2.1,R.gauss(6.6,1.15))),1); votes=int(R.lognormvariate(8.3,1.7))+12
    age=R.choice({"Horror":[16,16,18],"Thriller":[12,16,16],"Action":[12,16,18],"Documentary":[0,0,6],"Comedy":[6,12,12],"Romance":[6,12],"Fantasy":[6,12,12]}.get(g,[6,12,16]))
    cr=({0:"G",6:"PG",12:"PG-13",16:"R",18:"NC-17"} if m else {0:"TV-G",6:"TV-PG",12:"TV-14",16:"TV-MA",18:"TV-MA"})[age]
    ns=ne=""; end=""; st="Released"
    if not m:
        ne=R.randint(4,15); ns=1 if ne<8 else 2 if ne<12 else R.choice([2,3]); ns=min(ns,2026-y+1)
        cnt=[ne//ns+(k<ne%ns) for k in range(ns)]; ab=0; rnk=0
        for sn,c in enumerate(cnt,1):
            start=dt.date(y+sn-1,rd.month,min(rd.day,28))
            if start+dt.timedelta(7*(c-1))>today: start=today-dt.timedelta(7*(c-1))
            if sn==1: rd=start; y=start.year
            for en in range(1,c+1):
                ab+=1; ad=start+dt.timedelta(7*(en-1))
                W1="Broken Second Silent Last Hidden Wrong Red Empty Long Borrowed Cold Open".split(); W2="Door Letter Promise Guest Bridge Witness Storm Key Supper Signal Garden Debt".split()
                et="Pilot" if ab==1 and R.random()<.4 else R.choice([lambda:f"The {R.choice(W1)} {R.choice(W2)}",lambda:f"{R.choice(W2)}s and {R.choice(W2)}s",lambda:f"{R.choice(['Before','After','Under','Without'])} the {R.choice(W2)}",lambda:R.choice(["Homecoming","Loose Ends","Aftermath","Crossroads","Reckoning","Fallout","Old Friends"]),lambda:f"A {R.choice([w for w in W1 if w not in('Empty','Open','Last')])} {R.choice(W2)}"])()
                eps.append(dict(episode_id=next_id("E",5),series_id=tid,series_title=t,season_number=sn,episode_number=en,absolute_number=ab,episode_code=f"S{sn:02d}E{en:02d}",title=et,air_date=ad.isoformat(),runtime_minutes=rt+R.randint(-3,4),rating=round(min(9.8,max(2,rating+R.gauss(0,.5))),1),votes=max(5,int(votes*R.uniform(.03,.15)))))
        end=int(eps[-1]["air_date"][:4]); st="Returning Series" if end>=2025 and R.random()<.7 else R.choice(["Ended","Ended","Canceled"])
        if st=="Returning Series": end=""
    blank=lambda v,p:"" if R.random()<p else v
    sortt=next((t[len(a):]+", "+a.strip() for a in("The ","A ") if t.startswith(a)),t)
    bud=int(R.lognormvariate(16.3,1.1))//10000*10000 if m else ""
    cn=[a["name"] for a in cast]; style=R.random()
    aids={f"actor_{k+1}_id":(cast[k]["actor_id"] if k<n else "") for k in range(5)}
    ytxt=str(y) if m else (f"{y}–{end}" if end!=y else str(y))
    return dict(id=tid,type=ty,title=t,original_title=o,localized_title=blank(de,.1),localized_title_language="de",sort_title=sortt,
     release_year=y,release_date=rd.isoformat(),release_date_text=blank(rd.strftime(R.choice(["%d.%m.%Y","%m/%d/%Y","%B %d, %Y","%b %Y"])),.12),year_label=f"({ytxt})" if R.random()<.2 else ytxt,production_year=blank(y-R.choice([0,0,1,1,2]),.15),end_year=end,status=st,
     genre=g,genres="|".join(gs),category=blank(R.choice(VARIANT[g]),.1),keywords="|".join(R.sample(KW[g].split(";"),3)),
     description=desc,short_description=blank(short,.08),tagline=blank(R.choice(opts(tag,";")),.25),
     runtime_minutes=rt,runtime_text=blank(R.choice([f"{rt//60}h {rt%60:02d}m" if rt>=60 else f"{rt}m",f"{rt} min",f"PT{rt}M"]),.1),
     rating=rating,rating_count=votes,user_score_percent=blank(max(5,min(99,round(rating*10+R.gauss(0,4)))),.1),stars=blank(round(rating)/2,.1),critic_score=blank(max(4,min(100,round(rating*10+R.gauss(0,13)))),.3),
     content_rating=cr,min_age=blank(age,.08),original_language=lc,language=blank(LANG[lc],.08),country=ctry,country_code=blank(cc,.08),
     director=R.choice(crew),writer=blank(R.choice(crew),.12),studio=R.choice(studios),network="" if m else R.choice(nets),
     **aids,lead_actor=blank(cn[0],.1),cast_names=("; ".join(a["sort_name"] for a in cast) if style<.2 else ", ".join(cn)),
     seasons_count=ns,episodes_count=ne,budget_usd=blank(bud,.3) if m else "",revenue_usd=blank(int(bud*R.lognormvariate(.5,.9)),.35) if m else "",
     external_id=blank(f"xm{R.randint(10**6,10**7-1)}",.1),legacy_id=blank(R.randint(100,99999),.4),source=R.choice(["import_a","import_b","manual"]),updated_at=(dt.datetime(2024,1,1)+dt.timedelta(minutes=R.randint(0,1500000))).isoformat()+"Z"),eps
for w in work:
    row,eps=make_title(next_id("T",4),*w,TODAY); T.append(row); E.extend(eps)
for a in A: a["title_count"]=use[a["actor_id"]]
write("gen1","titles.csv",T); write("gen1","actors.csv",A); write("gen1","episodes.csv",E)

# later generations: each starts from the one before, three months later
NOUNS=[("Lanterns","Laternen"),("Orchards","Obstgärten"),("Mirrors","Spiegel"),("Bells","Glocken"),("Ashes","Aschen"),("Wolves","Wölfe"),("Rivers","Flüsse"),("Strangers","Fremde"),("Ghosts","Geister"),("Engines","Maschinen"),
("Saints","Heilige"),("Lighthouses","Leuchttürme"),("Thieves","Diebe"),("Echoes","Echos"),("Gardens","Gärten"),("Kings","Könige"),("Storms","Stürme"),("Letters","Briefe"),("Bridges","Brücken"),("Shadows","Schatten")]
PLACES="Harrowgate Velmont Quillby Ostermark Brannock Lissard Fenmouth Corvale Duskmoor Ambergate Wrenfield Tolvik Saltcombe Marrowdeep Kestrelbay Ravensholt Ilverton Grimhollow Pellucid Cayne Ashbury Vey".split()
EW1="Broken Second Silent Last Hidden Wrong Red Empty Long Borrowed Cold Open".split(); EW2="Door Letter Promise Guest Bridge Witness Storm Key Supper Signal Garden Debt".split()
FILLS={"localized_title":lambda r:by.get(r["title"],""),"tagline":lambda r:R.choice(opts(P[r["genre"]][3],";")),"writer":lambda r:R.choice(crew),
"language":lambda r:LANG[r["original_language"]],"country_code":lambda r:next((c for v in CTRY.values() for n,c in v if n==r["country"]),"")}
def new_work():
    while 1:
        n,p=R.choice(NOUNS),R.choice(PLACES); t=f"{n[0]} of {p}"
        if t not in by: by[t]=f"{n[1]} von {p}"; return ["movie" if R.random()<.7 else "series",R.choice(list(TITLES)),t,by[t],"en",t]
def modify(row,eps,today):
    row=dict(row); eps=[dict(e) for e in eps]
    kinds=R.sample(["votes","fill","runtime"],R.choice([1,1,2]))+(["episodes"] if row["status"]=="Returning Series" else [])
    if "fill" in kinds:
        blanks=[k for k in FILLS if row[k]==""]
        if blanks: k=R.choice(blanks); row[k]=FILLS[k](row)
        else: kinds.append("votes")
    if "votes" in kinds:
        row["rating_count"]=int(int(row["rating_count"])*R.uniform(1.05,1.4))+1; row["rating"]=round(min(9.4,max(2.1,float(row["rating"])+R.gauss(0,.15))),1)
        if row["stars"]!="": row["stars"]=round(row["rating"])/2
    if "runtime" in kinds:
        rt=int(row["runtime_minutes"])+R.choice([-3,-2,-1,1,2,3]); row["runtime_minutes"]=rt
        if row["runtime_text"]!="": row["runtime_text"]=f"{rt} min"
    if "episodes" in kinds:
        last=eps[-1]; sn=int(last["season_number"]); en=int(last["episode_number"]); ab=int(last["absolute_number"])
        if R.random()<.4: sn+=1; en=0
        c=R.randint(1,4); start=max(dt.date.fromisoformat(last["air_date"])+dt.timedelta(7),today-dt.timedelta(7*(c-1)+R.randint(0,40)))
        for k in range(c):
            en+=1; ab+=1
            eps.append(dict(last,episode_id=next_id("E",5),season_number=sn,episode_number=en,absolute_number=ab,episode_code=f"S{sn:02d}E{en:02d}",title=f"The {R.choice(EW1)} {R.choice(EW2)}",
                air_date=(start+dt.timedelta(7*k)).isoformat(),runtime_minutes=int(row["runtime_minutes"])+R.randint(-3,4),rating=round(min(9.8,max(2,float(row["rating"])+R.gauss(0,.5))),1),votes=max(5,int(int(row["rating_count"])*R.uniform(.03,.15)))))
        row["seasons_count"]=sn; row["episodes_count"]=ab
        if R.random()<.3: row["status"]="Ended"; row["end_year"]=int(eps[-1]["air_date"][:4])
    row["updated_at"]=(dt.datetime.combine(today,dt.time())-dt.timedelta(minutes=R.randint(0,60*24*80))).isoformat()+"Z"
    return row,eps
def write_generation(n,rows,episodes):
    counts=Counter(r[f"actor_{k}_id"] for r in rows for k in range(1,6) if r[f"actor_{k}_id"])
    write(f"gen{n}","titles.csv",rows); write(f"gen{n}","actors.csv",[dict(a,title_count=counts[a["actor_id"]]) for a in A])
    write(f"gen{n}","episodes.csv",[e for r in rows for e in episodes[r["id"]]])
dates=[TODAY]; rows=T; episodes={r["id"]:[e for e in E if e["series_id"]==r["id"]] for r in T}
for n in range(2,ARGS.generations+1):
    today=dates[-1]+dt.timedelta(91); dates.append(today)
    ids=[r["id"] for r in rows]; assert ARGS.removed+ARGS.modified<=len(ids), "More titles to remove and modify than a generation holds"
    removed=set(R.sample(ids,ARGS.removed)); kept=[r for r in rows if r["id"] not in removed]
    # at least one returning series, so every generation also changes episodes
    returning=[r["id"] for r in kept if r["status"]=="Returning Series"]; modified=set(R.sample(returning,1) if returning and ARGS.modified else [])
    modified|=set(R.sample([r["id"] for r in kept if r["id"] not in modified],ARGS.modified-len(modified))); changes=[]
    nxt=[]; eps_next={}
    for r in rows:
        if r["id"] in removed: changes.append(dict(id=r["id"],change="removed",fields="")); continue
        if r["id"] in modified:
            new,eps=modify(r,episodes[r["id"]],today)
            fields=[k for k in new if new[k]!=r[k]]+(["episodes"] if eps!=episodes[r["id"]] else [])
            changes.append(dict(id=r["id"],change="modified",fields="|".join(fields))); r=new; episodes_of=eps
        else: episodes_of=episodes[r["id"]]
        nxt.append(r); eps_next[r["id"]]=episodes_of
    for _ in range(ARGS.added):
        r,eps=make_title(next_id("T",4),*new_work(),today); nxt.append(r); eps_next[r["id"]]=eps
        changes.append(dict(id=r["id"],change="added",fields=""))
    rows,episodes=nxt,eps_next
    write_generation(n,rows,episodes); write(f"gen{n}","changes.csv",sorted(changes,key=lambda c:c["id"]))
with open(os.path.join(OUT,"manifest.json"),"w",encoding="utf-8") as f:
    json.dump(dict(seed=SEED,generations=ARGS.generations,added=ARGS.added,modified=ARGS.modified,removed=ARGS.removed,generation_dates=[d.isoformat() for d in dates]),f,indent=2)
