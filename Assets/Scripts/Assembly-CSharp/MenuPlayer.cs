public class MenuPlayer
{
	public string name;

	public CharacterType character;

	public long elo;

	public MenuPlayer(string name, CharacterType character, long elo)
	{
		this.name = name;
		this.character = character;
		this.elo = elo;
	}

	public string getName()
	{
		return name;
	}

	public void setCharacter(CharacterType characterArg)
	{
		character = characterArg;
	}

	public CharacterType getCharacter()
	{
		return character;
	}
}
