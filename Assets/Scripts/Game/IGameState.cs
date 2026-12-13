using System.Collections.Generic;

namespace Carcassonne {
    // Автомат просуває поточний стан на один крок.
    public interface IGameState {
        TurnState Phase { get; }
        void Advance(GameStateMachine game);
    }

    // Розділяє звичайні плитки, проміжні плитки річки та стартові плитки.
    public class SetupState : IGameState {
        private List<TileData> _tiles;
        private TileData _baseStarter;
        private TileData _riverSource;
        private TileData _riverLake;
        private int _botCount;
        private PlayerColor _humanColor;

        public TurnState Phase {
            get { return TurnState.Setup; }
        }

        public SetupState(TileData[] tiles, TileData baseStarter, TileData riverSource, TileData riverLake,
            int botCount, PlayerColor humanColor) {
            _tiles = new List<TileData>(tiles);
            _baseStarter = baseStarter;
            _riverSource = riverSource;
            _riverLake = riverLake;
            _botCount = botCount;
            _humanColor = humanColor;
        }

        public void Advance(GameStateMachine game) {
            List<TileData> river = new List<TileData>();
            List<TileData> terrain = new List<TileData>();
            foreach (TileData tile in _tiles) {
                if (tile == null || tile == _baseStarter) continue;
                if (tile == _riverSource || tile == _riverLake) continue;

                if (tile.Set == TileSet.Base) {
                    for (int copy = 0; copy < tile.Count; copy++) terrain.Add(tile);
                } else if (game.ExpansionsEnabled && tile.Set == TileSet.River) {
                    for (int copy = 0; copy < tile.Count; copy++) river.Add(tile);
                }
            }

            game.StartGame(_baseStarter, _riverSource, river, _riverLake, terrain, _humanColor, _botCount);
            game.ChangeState(new DrawTileState());
        }
    }

    // Бере наступну плитку або запускає фінальний підрахунок після вичерпання колоди.
    public class DrawTileState : IGameState {
        public TurnState Phase {
            get { return TurnState.DrawTile; }
        }

        public void Advance(GameStateMachine game) {
            if (game.DrawPlayableTile()) game.ChangeState(new PlaceTileState());
            else game.ChangeState(new GameOverState());
        }
    }

    // Чекає на клік гравця або викладає плитку бота.
    public class PlaceTileState : IGameState {
        public TurnState Phase {
            get { return TurnState.PlaceTile; }
        }

        public void Advance(GameStateMachine game) {
            if (game.IsBotTurn) game.PlaceBotTile();
        }
    }

    // Чекає на фігурку або пропуск, а за бота обирає автоматично.
    public class PlaceMeepleState : IGameState {
        public TurnState Phase {
            get { return TurnState.PlaceMeeple; }
        }

        public void Advance(GameStateMachine game) {
            if (game.IsBotTurn) game.PlayBotMeeple();
        }
    }

    // Нараховує очки за завершені об’єкти перед зміною гравця.
    public class EvaluateTurnState : IGameState {
        public TurnState Phase {
            get { return TurnState.ScoreCompleted; }
        }

        public void Advance(GameStateMachine game) {
            game.ScoreCompleted();
            game.ChangeState(new NextTurnState());
        }
    }

    // Передає хід по колу, після чого новий гравець пробує витягнути плитку.
    public class NextTurnState : IGameState {
        public TurnState Phase {
            get { return TurnState.NextTurn; }
        }

        public void Advance(GameStateMachine game) {
            game.NextPlayer();
            game.ChangeState(new DrawTileState());
        }
    }

    // Рахує решту об’єктів і ферми та відкриває підсумковий рахунок.
    public class GameOverState : IGameState {
        public TurnState Phase {
            get { return TurnState.FinalScoring; }
        }

        public void Advance(GameStateMachine game) {
            game.ScoreFinal();
        }
    }
}
