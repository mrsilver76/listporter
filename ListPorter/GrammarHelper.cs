/*
 * ListPorter - Upload standard or extended .m3u playlist files to Plex Media Server.
 * Copyright (C) 2020 Richard Lawrence
 * 
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU General Public License
 * as published by the Free Software Foundation; either version 2
 * of the License, or (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program; if not, see
 * < https://www.gnu.org/licenses/>.
 */

namespace ListPorter
{
    /// <summary>Builds counts such as "1 track" or "1,234 tracks".</summary>
    internal sealed class GrammarHelper
    {
        /// <summary>
        /// Pluralises a string based on the number provided.
        /// </summary>
        /// <param name="number">The count to describe.</param>
        /// <param name="singular">The text to use when the number is 1.</param>
        /// <param name="plural">The text to use for any other number.</param>
        /// <returns>The number followed by the singular or plural text, for example '1 track' or '1,234 tracks'.</returns>
        public static string Pluralise(int number, string singular, string plural)
        {
            if (number == 1)
                return $"{number} {singular}";
            else
                return $"{number:N0} {plural}";
        }
    }
}
