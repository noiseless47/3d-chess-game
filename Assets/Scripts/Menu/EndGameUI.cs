using System;
using System.Collections;
using System.Collections.Generic;
using ChessModel;
using UnityEngine;
using UnityEngine.UI;

public class EndGameUI : MonoBehaviour {
    
    public GameObject EndGameMenu;
    public MainMenuScpirt MenuScpirt;
    public BoardManager BoardManager;
    private Text _WinText;

    private void Start()
    {
        _WinText = GetComponentInChildren<Text>();
        EndGameMenu.SetActive(false);
    }

    public void EndGameNull()
    {
        EndGameDraw("Stalemate");
    }

    public void EndGameDraw(string result)
    {
        if (EndGameMenu != null)
            EndGameMenu.SetActive(false);
        if (_WinText != null)
            _WinText.text = result;
    }
    
    public void EndGameWin(ChessColor color)
    {
        if (EndGameMenu != null)
            EndGameMenu.SetActive(false);
        if (_WinText != null)
            _WinText.text = color == ChessColor.White ? "White Wins!" : "Black Wins!";
    }
    
    public void RestartGame()
    {
        BoardManager.RestartGame();
        EndGameMenu.SetActive(false);
    }
    
    public void BackToMenu()
    {
        EndGameMenu.SetActive(false);
        MenuScpirt.BackToMenu();
    }
}
