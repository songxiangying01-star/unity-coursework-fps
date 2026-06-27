using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class ServerListManager : MonoBehaviour
{
    private const string LocalServerIp = "127.0.0.1";
    private const int LocalServerPort = 26950;
    public static ServerListManager instance { get; private set; }
    public GameObject serverListItemToInstantiate;
    public GameObject parentToParentInstantiatedServerListItemsTo;

    List<GameObject> serverListItems = new List<GameObject>();
    public static List<SavedServer> serverList = new List<SavedServer>();
    int currentlySelectedServerID = -1; // -1 for unselected

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
            Destroy(this);
    }

    private void Start()
    {
        //ServerListGetter.instance.TryGettingServerListFromTheMaster();
    }

    public void LoadServerListFromFile()
    {
        // destroy the old gameobjects
        for (int i = 0; i < serverListItems.Count; i++)
        {
            Destroy(serverListItems[i]);
        }

        serverList.Clear(); // clear from previous records
        if (File.Exists(Config.SERVERLIST_SAVE_PATH))
        {
            string data = File.ReadAllText(Config.SERVERLIST_SAVE_PATH);
            SavedServerList loaded = JsonUtility.FromJson<SavedServerList>("{\"servers\":" + data + "}");
            if (loaded != null && loaded.servers != null)
                serverList = loaded.servers;
        }

        serverListItems.Clear();
        Debug.Log("server list updated.");
        InstantiateNewServerListItems();
    }


    void InstantiateNewServerListItems()
    {
        int counter = 0;
        foreach (SavedServer savedServer in serverList)
        {
            GameObject instantiatedObj = Instantiate(serverListItemToInstantiate, parentToParentInstantiatedServerListItemsTo.GetComponent<Transform>());
            serverListItems.Add(instantiatedObj);
            ServerListItem item = instantiatedObj.GetComponent<ServerListItem>();
            item.mapText.text = savedServer.map_name;
            item.nameText.text = savedServer.server_name;
            item.pingText.text = savedServer.ping.ToString();
            item.ip = savedServer.ip;
            item.playersText.text = string.Format("{0}/{1}", savedServer.player_count.ToString(), savedServer.max_players.ToString());
            item.id += counter++;
        }
    }

    /// <summary>
    /// This method gets called when the user presses the 
    /// button.
    /// Will connect us to the selected server.
    /// </summary>
    public void ConnectToSelectedServer()
    {
        ConnectToLocalServer();
    }

    public void ConnectToLocalServer()
    {
        string username = UIManager.instance.usernameField.text;
        if (string.IsNullOrWhiteSpace(username))
        {
            username = "playerA";
            UIManager.instance.usernameField.text = username;
        }

        Debug.Log("Connecting to local coursework server...");
        UIManager.instance.SetState(UIManager.MenuState.loading_screen);
        Client.instance.ip = LocalServerIp;
        Client.instance.port = LocalServerPort;
        Client.instance.ConnectToServer(username);
    }

    /// <summary>Attempts to connect to the server.</summary>
    void ConnectToServer(string ip_addr, SavedServer ss)
    {
        Debug.Log("trying to connect to ip: " + ip_addr);
        UIManager.instance.SetState(UIManager.MenuState.loading_screen);
        Client.instance.ip = ip_addr;
        Client.instance.ConnectToServer(UIManager.instance.usernameField.text);
    }

    public void SetNewSelected(int id)
    {
        // reset previously selected button color
        if (currentlySelectedServerID >= 0)
        {
            serverListItems[currentlySelectedServerID].GetComponent<ServerListItem>().ResetColor();
        }

        currentlySelectedServerID = id;

        serverListItems[currentlySelectedServerID].GetComponent<ServerListItem>().SetSelectColor();
    }
}

[Serializable]
public class SavedServerList
{
    public List<SavedServer> servers = new List<SavedServer>();
}

[Serializable]
public class SavedServer
{
    public string server_name;
    public string map_name;
    public string ip;
    public string motd;
    public byte player_count;
    public byte max_players;
    public byte ping;

    public int add_time;

    public SavedServer()
    {
    }

    public SavedServer(string _server_name, string _map_name, string _ip, byte _player_count, byte _ping, int _add_time, byte _max_players, string _motd)
    {
        server_name = _server_name;
        map_name = _map_name;
        ip = _ip;
        player_count = _player_count;
        ping = _ping;
        add_time = _add_time;
        max_players = _max_players;
        motd = _motd;
    }

    public override string ToString()
    {
        return server_name + ", " + map_name + ", " + player_count + ", " + ping + ", " + add_time + "," + max_players + ", " + motd;
    }
}
