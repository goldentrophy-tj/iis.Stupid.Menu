/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/PartyWords.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    /// <summary>The words for guessing. Only their numbers are sent, so nobody can put in words of their own.</summary>
    public static class PartyWords
    {
        // Other ways to say the same thing come after a slash
        private static readonly string[] animals = Split("Banana slug,Bat,Bear,Beaver,Bee,Butterfly,Camel,Cat/Kitten,Caterpillar,Chameleon,Chicken/Hen,Cow,Crab,Crocodile/Alligator,Deer,Dinosaur,Dog/Puppy,Dolphin,Donkey,Duck,Eagle,Elephant,Fish,Flamingo,Fox,Frog,Giraffe,Goat,Goldfish,Gorilla,Hamster,Hedgehog,Hippo/Hippopotamus,Horse,Jellyfish,Kangaroo,Koala,Ladybug/Ladybird,Lion,Lobster,Meerkat,Mole,Monkey,Mouse,Octopus,Ostrich,Otter,Owl,Panda,Parrot,Peacock,Penguin,Pig,Polar bear,Rabbit/Bunny,Raccoon,Rhino/Rhinoceros,Scorpion,Seahorse,Seal,Shark,Sheep,Skunk,Sloth,Snail,Snake,Spider,Squirrel,Starfish,Swan,Tiger,Turtle/Tortoise,Unicorn,Walrus,Whale,Wolf,Worm,Zebra");
        private static readonly string[] food = Split("Apple,Avocado,Bagel,Banana,Birthday cake,Bread,Broccoli,Burger/Hamburger/Cheeseburger,Burrito,Candy cane,Carrot,Cheese,Cherry,Chocolate,Coconut,Coffee,Cookie/Biscuit,Corn,Cotton candy/Candy floss,Cupcake,Donut/Doughnut,Egg/Fried egg,Fries/French fries/Chips,Garlic,Gingerbread man,Grapes,Honey,Hot chocolate,Hot dog,Ice cream,Lasagna,Lemon,Lollipop,Mango,Marshmallow,Meatball,Milk,Mushroom,Noodles,Onion,Orange,Pancake,Peanut,Pear,Pickle,Pineapple,Pizza,Popcorn,Potato,Pretzel,Pumpkin,Salad,Sandwich,Soup,Spaghetti,Strawberry,Sushi,Taco,Toast,Tomato,Waffle,Watermelon");
        private static readonly string[] jobs = Split("Artist/Painter,Astronaut,Baker,Builder,Chef/Cook,Clown,Cowboy,Dancer,Dentist,Detective,Diver,DJ,Doctor,Farmer,Firefighter/Fireman,Fisherman,Gardener,Goalkeeper/Goalie,Hairdresser/Barber,Judge,Juggler,Knight,Lifeguard,Magician,Mail carrier/Mailman/Postman,Mechanic,Ninja,Photographer,Pilot,Pirate,Plumber,Police officer/Policeman/Cop,Princess,Referee,Robot,Sailor,Scientist,Singer,Skateboarder,Spy,Superhero,Surfer,Teacher,Vampire,Waiter,Weather reporter,Wizard,Zookeeper");
        private static readonly string[] things = Split("Airplane/Plane,Alarm clock,Anchor,Backpack,Balloon,Basketball,Bathtub,Bed,Bicycle/Bike,Binoculars,Book,Boomerang,Bridge,Broom,Bubble,Bus,Cactus,Camera,Campfire,Candle,Castle,Chair,Cloud,Compass,Computer,Crown,Door,Drum,Ear,Envelope/Letter,Feather,Fire truck,Flag,Flashlight/Torch,Flower,Fork,Ghost,Glasses,Globe,Glove,Guitar,Hammer,Hat,Headphones,Helicopter,Hot air balloon,House,Hourglass,Igloo,Iceberg,Island,Jacket,Key,Kite,Ladder,Lamp,Light bulb,Lighthouse,Lightning,Magnet,Map,Microphone,Microscope,Mirror,Moon,Mountain,Mustache/Moustache,Nose,Paintbrush,Palm tree,Paper plane,Parachute,Pencil,Piano,Pillow,Present/Gift,Pyramid,Rainbow,Ring,River,Robot arm,Rocket,Roller coaster,Roller skates,Rope,Sailboat,Sandcastle,Scarf,Scissors,Shoe,Shovel/Spade,Skateboard,Slide,Snowflake,Snowman,Soccer ball/Football,Sock,Spoon,Stairs,Star,Submarine,Suitcase,Sun,Sunglasses,Swing,Sword,Table,Telescope,Television/TV,Tent,Tooth,Toothbrush,Tractor,Traffic light,Train,Treasure chest,Tree,Trophy,Trumpet,Tornado,Umbrella,Vacuum cleaner/Vacuum/Hoover,Violin,Volcano,VR headset,Wallet,Washing machine,Waterfall,Wheel,Whistle,Windmill,Window,Yo-yo");
        private static readonly string[] known = Split("Aladdin,Alice in Wonderland/Alice,Bigfoot,Captain Hook,Cinderella,Cleopatra,Cupid,Dracula,Frankenstein's monster/Frankenstein,Goldilocks,Hercules,Humpty Dumpty,Jack and the Beanstalk/Jack,Julius Caesar/Caesar,King Arthur,Leonardo da Vinci/Da Vinci,Little Red Riding Hood/Red Riding Hood,Loch Ness Monster/Nessie,Medusa,Merlin,Mozart,Napoleon,Peter Pan,Pinocchio,Puss in Boots,Rapunzel,Robin Hood,Robinson Crusoe,Santa Claus/Santa,Sherlock Holmes,Sleeping Beauty,Snow White,The Big Bad Wolf/Big Bad Wolf,The Easter Bunny/Easter Bunny,The Grim Reaper/Grim Reaper,The Headless Horseman/Headless Horseman,The Invisible Man/Invisible Man,The Little Mermaid/Mermaid,The Mad Hatter/Mad Hatter,The Man in the Moon/Man in the Moon,The Mummy/Mummy,The Queen of Hearts/Queen of Hearts,The Sandman/Sandman,The Tin Man/Tin Man,The Tooth Fairy/Tooth Fairy,Thor,Tom Thumb,William Shakespeare/Shakespeare,Zeus,Zorro");
        private static readonly string[] acts = Split("Bowling,Boxing,Brushing your teeth/Brushing teeth,Building a snowman,Catching a butterfly,Climbing a ladder,Conducting an orchestra/Conductor,Cooking,Dancing,Digging a hole/Digging,Driving a car/Driving,Eating spaghetti,Falling asleep/Sleeping,Feeding a dog,Fishing,Flying a kite,Flying like a bird/Flying,Giving a speech,Ice skating,Juggling,Jumping rope/Skipping rope,Lifting weights/Weight lifting,Looking for your keys,Milking a cow,Opening a present,Painting a wall/Painting,Playing baseball/Baseball,Playing basketball/Basketball,Playing drums/Drums/Drumming,Playing golf/Golf,Playing guitar/Guitar,Playing hide and seek/Hide and seek,Playing piano/Piano,Playing tennis/Tennis,Pulling a rope/Tug of war,Reading a map,Riding a bike,Riding a horse,Riding a roller coaster/Roller coaster,Rowing a boat/Rowing,Shooting an arrow/Archery,Singing,Skiing,Sneaking,Sneezing,Stuck in a box,Surfing,Swimming,Taking a photo/Taking a picture,Taking a selfie,Taking a shower/Showering,Throwing a snowball/Snowball fight,Trying not to laugh,Tying your shoes,Vacuuming,Walking a dog,Walking a tightrope/Tightrope,Walking against the wind,Washing a window/Cleaning windows,Waving goodbye/Waving");

        public static readonly string[] All = animals.Concat(food).Concat(jobs).Concat(things).Concat(known).Concat(acts).ToArray();
        public static readonly string[] Kinds = { "Mixed", "Animals", "Food", "People", "Things", "Characters" };

        private static readonly string[][] sets = { animals, food, jobs, things, known, acts };
        private static readonly string[] fillers = { "a", "an", "the", "am", "i", "is", "it", "its", "my", "your", "be", "maybe", "think", "im", "are", "you", "this", "that", "um", "uh" };

        private static string[] Split(string words) => words.Split(',');

        /// <summary>The numbers of the words in a part of All: 0 animals, 1 food, 2 jobs, 3 things, 4 characters, 5 actions.</summary>
        public static IEnumerable<int> Set(int set) => Enumerable.Range(sets.Take(set).Sum(one => one.Length), sets[set].Length);

        public static string Of(int word) => word >= 0 && word < All.Length ? All[word].Split('/')[0] : "";

        /// <summary>2 is right, 1 is almost right and 0 is wrong.</summary>
        public static int Judge(string guess, int word)
        {
            if (word < 0 || word >= All.Length)
                return 0;
            string[] said = Plain(guess);
            if (said.Length == 0)
                return 0;
            bool close = false;
            foreach (string answer in All[word].Split('/'))
            {
                string[] wanted = Plain(answer);
                string whole = string.Concat(wanted);
                // The answer may be anywhere in what was said, like in "am I a banana"
                for (int from = 0; from < said.Length; from++)
                {
                    string part = "";
                    for (int to = from; to < said.Length && part.Length < whole.Length + 3; to++)
                    {
                        part += said[to];
                        if (part == whole || part == whole + "s" || part + "s" == whole || part == whole + "es")
                            return 2;
                        close |= whole.Length > 3 && Away(part, whole) <= (whole.Length > 7 ? 2 : 1);
                    }
                }
                close |= wanted.Length > 1 && wanted.Any(one => one.Length > 3 && said.Contains(one));
            }
            return close ? 1 : 0;
        }

        private static string[] Plain(string text)
        {
            StringBuilder plain = new StringBuilder();
            foreach (char letter in text ?? "")
                if (char.IsLetterOrDigit(letter))
                    plain.Append(char.ToLowerInvariant(letter));
                else if (letter != '\'' && plain.Length > 0 && plain[plain.Length - 1] != ' ')
                    plain.Append(' ');
            string[] words = plain.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), left = words.Where(one => !fillers.Contains(one)).ToArray();
            return left.Length > 0 ? left : words;
        }

        private static int Away(string a, string b)
        {
            if (Math.Abs(a.Length - b.Length) > 2)
                return 9;
            int[] row = new int[b.Length + 1];
            for (int i = 0; i <= b.Length; i++)
                row[i] = i;
            for (int i = 1; i <= a.Length; i++)
            {
                int corner = row[0];
                row[0] = i;
                for (int n = 1; n <= b.Length; n++)
                {
                    int up = row[n];
                    row[n] = Math.Min(Math.Min(up, row[n - 1]) + 1, corner + (a[i - 1] == b[n - 1] ? 0 : 1));
                    corner = up;
                }
            }
            return row[b.Length];
        }

        /// <summary>Lines for the letters that are not known yet. Everyone can see this, so the word itself is never sent.</summary>
        public static string Hint(int word, int letters, int seed)
        {
            string text = Of(word);
            List<int> places = new List<int>();
            for (int i = 0; i < text.Length; i++)
                if (char.IsLetterOrDigit(text[i]))
                    places.Add(i);
            Random random = new Random(seed);
            HashSet<int> open = new HashSet<int>(places.OrderBy(_ => random.Next()).Take(Math.Min(letters, places.Count / 2)));
            StringBuilder hint = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
                hint.Append(places.Contains(i) && !open.Contains(i) ? '_' : text[i]);
            return hint.ToString();
        }
    }
}
