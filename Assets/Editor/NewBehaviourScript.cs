using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public class NewBehaviourScript : MonoBehaviour
{
    // Start is called before the first frame update
    [MenuItem("Tools/Clear")]
    private static void MyOption()
    {
        //清楚保存的数据
        PlayerPrefs.DeleteAll();
    }
}
