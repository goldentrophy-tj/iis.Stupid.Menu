/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbCrew.cs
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
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>A few threads of low priority for the heavy work on the map. They never take more than half of the processor.</summary>
    internal static class VbCrew
    {
        private sealed class Load
        {
            public Action<int, int> work;
            public int count, next, done;
            public Exception error;

            public void Go(int who)
            {
                for (int i; (i = Interlocked.Increment(ref next) - 1) < count;)
                {
                    try
                    {
                        if (!Stop)
                            work(i, who);
                    }
                    catch (Exception e)
                    {
                        error = e;
                    }
                    if (Interlocked.Increment(ref done) == count)
                        lock (this)
                            Monitor.PulseAll(this);
                }
            }
        }

        public static readonly int Size = Mathf.Clamp(Environment.ProcessorCount / 2 - 1, 1, 12);
        private static readonly SemaphoreSlim jobs = new SemaphoreSlim(0), starts = new SemaphoreSlim(0);
        private static Action job;
        private static Load load;
        private static bool made;
        /// <summary>What the job still has to do with Each is not wanted any more.</summary>
        public static volatile bool Stop;

        /// <summary>One at a time.</summary>
        public static Task Run(Action work)
        {
            if (!made)
            {
                made = true;
                for (int i = 0; i < Size; i++)
                {
                    int who = i;
                    new Thread(() => Live(who)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "iiMenu Ground" }.Start();
                }
            }
            TaskCompletionSource<bool> done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            job = () =>
            {
                try
                {
                    work();
                    done.SetResult(true);
                }
                catch (Exception e)
                {
                    done.SetException(e);
                }
            };
            jobs.Release();
            return done.Task;
        }

        private static void Live(int who)
        {
            while (true)
                if (who == 0)
                {
                    jobs.Wait();
                    job();
                }
                else
                {
                    starts.Wait();
                    Volatile.Read(ref load)?.Go(who);
                }
        }

        /// <summary>Only from a job. Calls it with every number below count and with the number of the thread it runs on, which is below Size.</summary>
        public static void Each(int count, Action<int, int> work)
        {
            if (count == 0)
                return;
            Load all = new Load { work = work, count = count };
            if (made && count > 1 && Size > 1)
            {
                Volatile.Write(ref load, all);
                starts.Release(Math.Min(count, Size) - 1);
            }
            all.Go(0);
            lock (all)
                while (Volatile.Read(ref all.done) < count)
                    Monitor.Wait(all);
            if (all.error != null)
                throw new AggregateException(all.error);
        }
    }
}
