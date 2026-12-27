using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class MessageBoardTests
    {
        private static ActiveFire Fire()
        {
            return new ActiveFire(1, 0f, 0f, 40, 4, FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None));
        }

        private static List<ActiveFire> Active(params ActiveFire[] fires) => new List<ActiveFire>(fires);

        [Fact]
        public void Start_line_is_gone_after_6_seconds_while_its_fire_still_burns()
        {
            var board = new MessageBoard();
            ActiveFire fire = Fire();
            board.Start(fire, "start", 0.0);

            board.Tick(5.9, Active(fire));
            Assert.Single(board.Lines);
            board.Tick(6.0, Active(fire));
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void The_board_shows_only_one_line()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 0.0);

            Assert.Single(board.Lines);
            Assert.Same(first, board.Lines[0].Fire);
            Assert.Equal(1, MessageBoard.MaxLines);
        }

        [Fact]
        public void At_most_2_messages_wait_and_a_third_drops_the_oldest_waiting_start()
        {
            var board = new MessageBoard();
            ActiveFire shown = Fire();
            ActiveFire second = Fire();
            ActiveFire third = Fire();
            ActiveFire fourth = Fire();
            board.Start(shown, "start", 0.0);
            board.Start(second, "start", 0.0); // waits
            board.Start(third, "start", 0.0); // waits
            board.Start(fourth, "start", 0.0); // the oldest waiting start, second, is dropped

            board.Tick(6.0, Active(shown, second, third, fourth));
            Assert.Single(board.Lines);
            Assert.Same(third, board.Lines[0].Fire);
            board.Tick(12.0, Active(shown, second, third, fourth));
            Assert.Same(fourth, board.Lines[0].Fire);
            board.Tick(18.0, Active(shown, second, third, fourth));
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void When_no_start_waits_a_third_result_drops_the_oldest_result()
        {
            var board = new MessageBoard();
            ActiveFire a = Fire();
            ActiveFire b = Fire();
            ActiveFire c = Fire();
            ActiveFire d = Fire();
            board.End(a, "lost", 0.0);
            board.End(b, "lost", 0.0); // waits
            board.End(c, "lost", 0.0); // waits
            board.End(d, "lost", 0.0); // b is dropped

            board.Tick(6.0, Active());
            Assert.Same(c, board.Lines[0].Fire);
            board.Tick(12.0, Active());
            Assert.Same(d, board.Lines[0].Fire);
        }

        [Fact]
        public void A_waiting_result_comes_before_a_waiting_start()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire lost = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 1.0); // waits
            board.End(lost, "lost", 2.0); // waits before second

            board.Tick(6.0, Active(first, second));
            Assert.Equal("lost", board.Lines[0].Key);
            board.Tick(12.0, Active(first, second));
            Assert.Same(second, board.Lines[0].Fire);
        }

        [Fact]
        public void Result_replaces_the_start_line_in_place_and_stays_6_seconds()
        {
            var board = new MessageBoard();
            ActiveFire fire = Fire();
            board.Start(fire, "start", 0.0);
            board.End(fire, "saved", 2.0);

            Assert.Single(board.Lines);
            BoardLine line = board.Lines[0];
            Assert.False(line.Started);
            Assert.Equal("saved", line.Key);
            Assert.Equal(8.0, line.Until, 9);
            board.Tick(7.9, Active());
            Assert.Single(board.Lines);
            board.Tick(8.0, Active());
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void A_waiting_start_is_dropped_when_its_fire_ends()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 1.0); // waits

            board.End(second, "saved", 2.0); // the waiting start goes, the result waits instead
            board.Tick(6.0, Active(first));

            Assert.Single(board.Lines);
            Assert.Same(second, board.Lines[0].Fire);
            Assert.Equal("saved", board.Lines[0].Key);
        }

        [Fact]
        public void When_only_results_wait_a_new_start_is_dropped_and_no_result_is_lost()
        {
            var board = new MessageBoard();
            ActiveFire shown = Fire();
            ActiveFire lostA = Fire();
            ActiveFire lostB = Fire();
            ActiveFire newStart = Fire();
            board.Start(shown, "start", 0.0);
            board.End(lostA, "lost", 0.0); // waits
            board.End(lostB, "lost", 0.0); // waits
            board.Start(newStart, "start", 0.0); // dropped: no start message waits

            board.Tick(6.0, Active(shown, newStart));
            Assert.Same(lostA, board.Lines[0].Fire);
            board.Tick(12.0, Active(shown, newStart));
            Assert.Same(lostB, board.Lines[0].Fire);
            board.Tick(18.0, Active(shown, newStart));
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void A_waiting_start_is_dropped_when_its_fire_is_no_longer_active()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 1.0); // waits

            board.Tick(6.0, Active(first)); // second is gone
            Assert.Empty(board.Lines);
            board.Tick(12.0, Active(first, second));
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void Close_removes_the_line()
        {
            var board = new MessageBoard();
            board.Start(Fire(), "start", 0.0);
            board.Close(board.Lines[0]);
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void Click_then_result_gives_a_new_line()
        {
            var board = new MessageBoard();
            ActiveFire fire = Fire();
            board.Start(fire, "start", 0.0);
            board.Close(board.Lines[0]);

            board.End(fire, "saved", 6.0);

            Assert.Single(board.Lines);
            Assert.Same(fire, board.Lines[0].Fire);
            Assert.False(board.Lines[0].Started);
            Assert.Equal("saved", board.Lines[0].Key);
        }

        [Fact]
        public void Clear_removes_lines_and_the_waiting_message()
        {
            var board = new MessageBoard();
            ActiveFire waitingFire = Fire();
            board.Start(Fire(), "start", 0.0);
            board.Start(waitingFire, "start", 1.0); // waits
            board.Clear();

            board.Tick(10.0, Active(waitingFire)); // the waiting fire is still burning, but Clear dropped its message
            Assert.Empty(board.Lines);
        }
    }
}
