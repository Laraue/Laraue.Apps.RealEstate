using Laraue.Apps.RealEstate.Prediction.AppServices;

namespace Laraue.Apps.RealEstate.UnitTests.Recognition;

public class PillowResizeTests
{
    private const int Width = 23;
    private const int Height = 17;

    private static byte[] Source() => Enumerable.Range(0, Width * Height * 3)
        .Select(i => (byte)((i * i * 31 + i * 7 + 13) % 251))
        .ToArray();

    /// <summary>
    /// The expected bytes are made by Pillow 11: Image.resize(size, Image.BILINEAR).
    /// </summary>
    [Theory]
    [InlineData(7, 5, "h1x/enyDoHqNfYB4d3lTen1yhGiDjHuAfGx+h1KHd3eAUYqKbnt5eo+caYB6gn9efn1ffn99hKKFfXx8V3yAeXN/jYZ1kIh7fX1ni4hWfnN8iUqKgYB/k16fhGuIa315V3h4e4KBknig")]
    [InlineData(31, 9, "ijCcYjN3bUteqHFeimVxbHN2aXh9hGyJaoVyeXN5oIJ11tZUz7GlfqqgTqKEmYGDaG9bin12sI2Oe35OYpc4ko88035Vt5Z/eHiYemGLo2FrmZJrb5B+gW6Gw0GE7jOwoVikZnSPW353ooRpgo58Y4SJamWGY5yYnHDI0T3L2DZ6bztrdVxlkXVufGSJc4dyW4pbWXFEmD8uV341PGpdQER8TZBFWpxlcoR1h2d7c4CZalNmczGDhibg50jSwI59pKBcnHR+hotkdXmUdHWeh41jkWZjnkStpjTanj6yh2t6eJCHbZSiY2CaiHdfiJB4cZKvUmDHOY12Oo1vVXiUiXyoZXd5aXV3iX2KgaJPoZ6UjqrHVMXXQHJVQGt8UmKNc19+aIFvfHpYhGNnbkafTipScy1DeEpJLH1QiUxYpVx0k3eHX3F5fpNsYXJ5MGajHN3oMMikXqdyg4JmWl2Xh150n3tglZNnY1mPeHGtaavLN+zjNrR1XI1xiYhqpqdmbZmHeGOClF9tpaVUW7g3eIE4kGdWbp6HdaFaeIFtd3KJcJuCmWCknn+FnL1tuNa2dL+ef4acp1uchZV0iHV3cX14VqF1g55vWmyNOnp9L71IelmtWVOqWGWOe41kcYeLiHligHszUpggxdoyzbJjsHR7klRea46RYH+fcF+LnFpWa39/cKRkncYx6eEcqXEufG1ba5eBeHRihneOd2ClWEiRUXk1Sk9xRC54PyNFon5xmGR3gWd3aIh0jHyVcZGNcIuNpmOdzbBjya2JnJ6kSqR/hIGIe3VtdHdhqn2OlnlZcos8b5I3xWBQso5ufpKGWnqLlWJmoZBsjJN3dW+ErkKc1zSltUGgY1yTUmlphoRmjZd1YJSRYWRxcH6AknutxTrl2iqZjDB1YU5qnIJxfmmFdoF1aJxbQZZOd0tBYmM8NYRRLkCYQmxfWIlZcItyh2d7cHOPZWB6ajtmeDfPxD3SzmmjnKpgs4eZjZF7dX2HeVa4iY2Di3Jpk0mOpDDvij3MhmmIf49qa5aYamaih2B/mnVyg5e0WYDQPYybNZpfS394iIyse3+RWG5kf3+VhJ9VnKp0rK7OWtLWcoqle3F7bIxj")]
    public void Resize_ReturnsTheSameBytesAsPillow(int width, int height, string expected)
    {
        var result = PillowResize.Resize(Source(), Width, Height, width, height);

        Assert.Equal(Convert.FromBase64String(expected), result);
    }
}
