using System.Collections;
using Gukmul;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class PrototypeSmokeTest
{
    [UnityTest]
    public IEnumerator DriveForward_ThenStopAtGoal_ShowsResult()
    {
        SceneManager.LoadScene("Prototype");
        yield return null;
        yield return null;

        var gm = Object.FindAnyObjectByType<GameManager>();
        Assert.IsNotNull(gm, "Prototype 씬에 GameManager가 없음");
        var bike = gm.bike;
        bike.readDevices = false;
        bike.throttle = 1f;
        Vector3 start = bike.transform.position;

        // 첫 방지턱(z=25)에 닿기 전까지만 달린다
        yield return new WaitForSeconds(2.5f);

        Assert.Greater(bike.transform.position.z - start.z, 12f, "2.5초 가속으로 12m 이상 가야 함");
        Assert.IsTrue(bike.Grounded, "평지에서는 땅에 붙어 있어야 함");
        Assert.Less(gm.soup.Amount, gm.soup.tuning.startAmount, "풀 가속 출발이면 국물이 조금은 쏟아져야 함");
        Assert.IsFalse(gm.Finished);

        // 목적지로 옮겨 세운다
        bike.throttle = 0f;
        var rb = bike.GetComponent<Rigidbody>();
        rb.linearVelocity = Vector3.zero;
        rb.position = bike.transform.position = gm.goal.position + Vector3.up * 0.02f;
        yield return new WaitForFixedUpdate();
        yield return null;
        yield return null;

        Assert.IsTrue(gm.Finished && gm.Delivered, "목적지에서 멈추면 배달 완료");
        Assert.IsTrue(gm.resultPanel.activeSelf, "결과 화면이 떠야 함");
    }
}
