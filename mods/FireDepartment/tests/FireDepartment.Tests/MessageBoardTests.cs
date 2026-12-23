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
        public void Start_line_stays_while_its_fire_is_active()
        {
            var board = new MessageBoard();
            ActiveFire fire = Fire();
            board.Start(fire, "start", 0.0);
            board.Tick(100.0, Active(fire));
            Assert.Single(board.Lines);
            Assert.True(board.Lines[0].Started);
        }

        [Fact]
        public void Start_line_is_removed_6_seconds_after_its_fire_has_left_active()
        {
            var board = new MessageBoard();
            ActiveFire fire = Fire();
            board.Start(fire, "start", 0.0);
            board.Tick(5.9, Active());
            Assert.Single(board.Lines);
            board.Tick(6.0, Active());
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void Result_replaces_start_line_in_place_without_waiting()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 5.0);
            board.End(first, "saved", 6.0); // 1 s after the last new line: the wait does not apply to a line in place

            Assert.Equal(2, board.Lines.Count);
            BoardLine line = board.Lines[0];
            Assert.Same(first, line.Fire);
            Assert.Equal("saved", line.Key);
            Assert.False(line.Started);
            Assert.Equal(6.0, line.Since, 9);
            Assert.Equal(12.0, line.Until, 9);
        }

        [Fact]
        public void Result_line_is_removed_when_its_until_has_passed()
        {
            var board = new MessageBoard();
            ActiveFire fire = Fire();
            board.Start(fire, "start", 0.0);
            board.End(fire, "saved", 10.0); // Until 16

            board.Tick(15.9, Active());
            Assert.Single(board.Lines);
            board.Tick(16.0, Active());
            Assert.Empty(board.Lines);
        }

        [Fact]
        public void New_message_shows_at_once_when_5_seconds_have_passed()
        {
            var board = new MessageBoard();
            board.Start(Fire(), "start", 0.0);
            board.Start(Fire(), "start", 5.0);
            Assert.Equal(2, board.Lines.Count);
        }

        [Fact]
        public void New_message_waits_for_5_seconds_since_the_last_new_line()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 4.9);
            Assert.Single(board.Lines);

            board.Tick(4.9, Active(first, second));
            Assert.Single(board.Lines);
            board.Tick(5.0, Active(first, second));
            Assert.Equal(2, board.Lines.Count);
            Assert.Same(second, board.Lines[1].Fire);
        }

        [Fact]
        public void Waiting_messages_show_one_after_the_other()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire third = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 1.0); // waits
            board.Start(third, "start", 2.0); // waits too

            board.Tick(5.0, Active(first, second, third));
            Assert.Equal(2, board.Lines.Count);
            Assert.Same(second, board.Lines[1].Fire);
            board.Tick(10.0, Active(first, second, third));
            Assert.Same(third, board.Lines[2].Fire);
        }

        [Fact]
        public void A_waiting_result_comes_before_a_waiting_start()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire lost = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 1.0);
            board.End(lost, "lost", 2.0);

            board.Tick(5.0, Active(first, second));
            Assert.Equal("lost", board.Lines[1].Key);
            board.Tick(10.0, Active(first, second));
            Assert.Same(second, board.Lines[2].Fire);
        }

        [Fact]
        public void Waiting_start_is_dropped_when_its_fire_is_no_longer_active()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 1.0); // waits

            board.Tick(5.0, Active(first)); // second is gone
            Assert.Single(board.Lines);
            board.Tick(10.0, Active(first, second));
            Assert.Single(board.Lines);
        }

        [Fact]
        public void Full_board_removes_the_oldest_start_line_shown_for_6_seconds()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire third = Fire();
            ActiveFire fourth = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 5.0);
            board.Start(third, "start", 10.0);

            board.Start(fourth, "start", 15.0); // first is still burning, but it has been shown for 15 s

            Assert.Equal(3, board.Lines.Count);
            Assert.Same(second, board.Lines[0].Fire);
            Assert.Same(fourth, board.Lines[2].Fire);
        }

        [Fact]
        public void Full_board_without_such_a_line_makes_the_new_message_wait()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire third = Fire();
            ActiveFire fourth = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 5.0);
            board.Start(third, "start", 10.0);
            board.End(first, "saved", 10.5); // results, Until 16.5
            board.End(second, "saved", 10.6); // Until 16.6
            board.End(third, "saved", 10.7); // Until 16.7

            board.Start(fourth, "start", 15.0); // 5 s have passed, but no line can make room
            Assert.Equal(3, board.Lines.Count);
            Assert.DoesNotContain(board.Lines, line => line.Fire == fourth);

            board.Tick(15.0, Active(fourth));
            Assert.Equal(3, board.Lines.Count);
            Assert.DoesNotContain(board.Lines, line => line.Fire == fourth);

            board.Tick(16.5, Active(fourth)); // the first result is removed, so there is room
            Assert.Equal(3, board.Lines.Count);
            Assert.Same(fourth, board.Lines[2].Fire);
        }

        [Fact]
        public void Evicted_fire_end_gives_a_new_result_line()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire third = Fire();
            ActiveFire fourth = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 5.0);
            board.Start(third, "start", 10.0);
            board.Start(fourth, "start", 15.0); // first is evicted while it burns

            board.End(first, "lost", 30.0); // no line of first: a new result line, second is evicted for room

            Assert.Equal(3, board.Lines.Count);
            Assert.Same(third, board.Lines[0].Fire);
            Assert.Same(fourth, board.Lines[1].Fire);
            Assert.Same(first, board.Lines[2].Fire);
            Assert.False(board.Lines[2].Started);
            Assert.Equal("lost", board.Lines[2].Key);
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
        public void Waiting_start_is_dropped_when_its_fire_ends()
        {
            var board = new MessageBoard();
            ActiveFire first = Fire();
            ActiveFire second = Fire();
            ActiveFire third = Fire();
            board.Start(first, "start", 0.0);
            board.Start(second, "start", 5.0);
            board.Start(third, "start", 7.0); // waits

            board.End(third, "saved", 8.0); // the waiting start is dropped, the result waits instead
            board.Tick(10.0, Active(first, second));

            Assert.Equal(3, board.Lines.Count);
            Assert.DoesNotContain(board.Lines, line => line.Fire == third && line.Started);
            BoardLine result = board.Lines[2];
            Assert.Same(third, result.Fire);
            Assert.Equal("saved", result.Key);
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
